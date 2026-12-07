"""Prepare verified release assets from a successful CI run. Draft only; no publish."""
import argparse
import json
import os
import re
import shutil
import subprocess
from pathlib import Path
from audit import validate, require, sha, read

HERE = Path(__file__).resolve().parent
YEARS = range(2024, 2028)
def gh(*args):
    return subprocess.check_output(["gh", *map(str,args)], text=True, encoding="utf-8").strip()
def api(repo, path):
    return json.loads(gh("api", f"repos/{repo}/{path}"))
def tag_commit(repo, tag):
    ref=api(repo, "git/ref/tags/"+tag)
    require(ref["ref"]=="refs/tags/"+tag,"Wrong tag reference")
    obj=ref["object"]
    for _ in range(4):
        if obj["type"]=="commit": return obj["sha"]
        require(obj["type"]=="tag","Unsupported tag")
        obj=api(repo,"git/tags/"+obj["sha"])["object"]
    raise ValueError("Tag depth")
def check_head(p, branch):
    require(api(p["repository"],"git/ref/heads/"+branch)["object"]["sha"]==p["commit"],"Channel branch moved")
def check_run(p, allow_current_in_progress=False):
    run=api(p["repository"],f"actions/runs/{p['run']}")
    completed=run.get("status")=="completed" and run.get("conclusion")=="success"
    publishing=allow_current_in_progress and run.get("status")=="in_progress" and run.get("conclusion") is None
    require((completed or publishing) and run["head_sha"]==p["commit"] and run["workflow_id"]==p["workflowId"],"CI run identity")
    require(run["head_branch"].lower() in {"dev/update-2.0","dev/update-2.1","alpha","stable"},"Unexpected build branch")
    jobs=api(p["repository"],f"actions/runs/{p['run']}/jobs?per_page=100")["jobs"]
    for y in YEARS:
        matches=[j for j in jobs if j["name"]==f"Update2 candidate / Revit {y}"]
        require(len(matches)==1 and matches[0]["conclusion"]=="success",f"Missing successful Revit {y} build")
def collect(p, channels, output):
    check_run(p)
    require(not output.exists(),"Fresh output required")
    output.mkdir(parents=True)
    for y in YEARS:
        source=output/"source"/str(y)
        source.mkdir(parents=True)
        gh("run","download",p["run"],"--repo",p["repository"],"--name",p["artifact"]+str(y),"--dir",source)
        hashes={}
        for channel in channels:
            dest=output/"checked"/str(y)/channel
            dest.mkdir(parents=True)
            hashes[channel]=validate(p,y,channel,source,dest,output/"pe"/str(y))
            stem=f"{p['product']}-v{p['version']}-Revit{y}"
            release=output/"assets"/channel
            release.mkdir(parents=True,exist_ok=True)
            folder=dest/p["folder"]
            shutil.copyfile(folder/"seed.zip",release/(stem+".zip"))
            shutil.copyfile(folder/"seed-release.txt",release/(stem+"-release.txt"))
        if len(channels)==2: require(hashes["Stable"]==hashes["Alpha"],"Channel payload mismatch")
    for channel in channels:
        release=output/"assets"/channel
        files=sorted(release.iterdir())
        require(len(files)==8,"Release asset count")
        (release/"SHA256SUMS.txt").write_text("".join(sha(read(x))+"  "+x.name+"\n" for x in files),encoding="ascii")
    print("Verified release assets only; no installation, no publication.")
def require_alpha(p, stable):
    tag="v"+p["version"]+"-alpha"
    require(tag_commit(p["repository"],tag)==p["commit"],"Alpha tag commit differs")
    release=api(p["repository"],"releases/tags/"+tag)
    require(release["tag_name"]==tag and not release["draft"] and release["prerelease"],"Published Alpha prerequisite")
    for path in stable.glob("*.zip"):
        matches=[a for a in release["assets"] if a["name"]==path.name]
        require(len(matches)==1 and matches[0]["digest"]=="sha256:"+sha(read(path)),"Stable must promote exact Alpha ZIP bytes")
    require(tag_commit(p["repository"],tag)==p["commit"],"Alpha tag moved")

def verify_published_release(p, tag, assets):
    release=api(p["repository"],"releases/tags/"+tag)
    require(release["tag_name"]==tag and not release["draft"] and release["prerelease"],"Published Alpha release identity")
    require(tag_commit(p["repository"],tag)==p["commit"],"Published tag commit mismatch")
    expected={x.name for x in assets.iterdir() if x.is_file()}
    rows=release.get("assets",[])
    require(len(rows)==len(expected) and {x["name"] for x in rows}==expected,"Published asset set mismatch")
    by_name={x["name"]:x for x in rows}
    for path in assets.iterdir():
        if not path.is_file(): continue
        row=by_name[path.name]
        require(row.get("state")=="uploaded" and row.get("size")==path.stat().st_size and
                row.get("digest")=="sha256:"+sha(read(path)),"Published asset digest mismatch: "+path.name)
    return release

def publish_catalog(p, assets):
    branch="wfas-update-catalog"
    remote=subprocess.run(["git","ls-remote","--heads","origin",branch],capture_output=True,text=True)
    require(remote.returncode==0,"Cannot inspect update catalog branch")
    if remote.stdout.strip():
        subprocess.run(["git","fetch","origin",branch],check=True)
        subprocess.run(["git","checkout","-B",branch,"FETCH_HEAD"],check=True)
    else:
        subprocess.run(["git","checkout","--orphan",branch],check=True)
        subprocess.run(["git","rm","-r","-f","."],check=True)
    for year in YEARS:
        stem=f"{p['product']}-v{p['version']}-Revit{year}"
        source=assets/(stem+"-release.txt")
        require(source.is_file(),"Missing release descriptor: "+source.name)
        destination=Path("catalog")/"Alpha"/("Revit"+str(year))/"latest.txt"
        destination.parent.mkdir(parents=True,exist_ok=True)
        shutil.copyfile(source,destination)
    subprocess.run(["git","add","--","catalog/Alpha"],check=True)
    diff=subprocess.run(["git","diff","--cached","--quiet"])
    require(diff.returncode in (0,1),"Cannot inspect catalog diff")
    if diff.returncode==1:
        subprocess.run(["git","config","user.name","github-actions[bot]"],check=True)
        subprocess.run(["git","config","user.email","41898282+github-actions[bot]@users.noreply.github.com"],check=True)
        subprocess.run(["git","commit","-m",f"Publish PBCord {p['version']} Alpha update catalog"],check=True)
        subprocess.run(["git","push","origin","HEAD:"+branch],check=True)
    for year in YEARS:
        stem=f"{p['product']}-v{p['version']}-Revit{year}"
        expected=read(assets/(stem+"-release.txt"),4096)
        actual=subprocess.check_output(["git","show",f"HEAD:catalog/Alpha/Revit{year}/latest.txt"])
        require(actual==expected,"Catalog pointer mismatch: Revit "+str(year))
    print("Published Alpha catalog pointers for Revit 2024–2027; Stable catalog untouched.")

def main():
    ap=argparse.ArgumentParser()
    ap.add_argument("--mode",choices=["check","prepare","draft"],required=True)
    ap.add_argument("--channel",choices=["Alpha","Stable"])
    ap.add_argument("--run",type=int)
    ap.add_argument("--approval",default="")
    ap.add_argument("--output",type=Path,required=True)
    a=ap.parse_args()
    p=json.loads((HERE/"product.json").read_text(encoding="utf-8"))
    require(os.environ.get("GITHUB_REPOSITORY")==p["repository"],"Wrong product repository")
    if a.mode=="check":
        require(os.environ.get("GITHUB_REF_NAME")=="dev/update-2.0","Check branch only")
        collect(p,["Alpha","Stable"],a.output)
        return
    require(os.environ.get("GITHUB_EVENT_NAME")=="workflow_dispatch","Manual workflow only")
    branch=os.environ["GITHUB_REF_NAME"]
    require(a.channel and branch.lower()==a.channel.lower() and a.run and a.run>0,"Select matching channel branch and successful CI run")
    p["commit"]=os.environ["GITHUB_SHA"]
    p["run"]=a.run
    p["version"]=Path("VERSION.txt").read_text(encoding="utf-8-sig").strip()
    p["loaderVersion"]=Path("src/Loader/VERSION.txt").read_text(encoding="utf-8-sig").strip()
    require(all(re.fullmatch(r"\d+\.\d+\.\d+",p[k]) for k in ("version","loaderVersion")),"Invalid version")
    check_head(p,branch)
    collect(p,[a.channel],a.output)
    if a.mode=="prepare": return
    require(a.approval=="REVIT_ACCEPTED","Explicit acceptance attestation required")
    assets=a.output/"assets"/a.channel
    if a.channel=="Stable": require_alpha(p,assets)
    check_head(p,branch)
    tag="v"+p["version"]+("-alpha" if a.channel=="Alpha" else "")
    # Refuse an existing tag (including tags without a release). Network failures fail closed.
    refs=gh("api","--paginate",f"repos/{p['repository']}/git/matching-refs/tags/{tag}", "--jq",".[].ref").splitlines()
    require("refs/tags/"+tag not in refs,"Tag already exists")
    args=["release","create",tag,"--repo",p["repository"],"--target",p["commit"],"--draft","--title",p["product"]+" "+p["version"]+" "+a.channel,"--notes",f"Draft only. Verified CI run {p['run']}; owner attests Revit acceptance. Review all assets before manual publication."]
    if a.channel=="Alpha": args+=["--prerelease"]
    args += [str(x) for x in sorted(assets.iterdir())]
    print(gh(*args))
    print("Draft created. No public release was published.")
if __name__=="__main__":
    main()
