"""Publish the already-built Update 2.1 core-only Alpha package to GitHub Releases and WFAS catalog."""
import argparse, io, json, os, shutil, subprocess, zipfile, re
from pathlib import Path
from audit import read, require, sha
from prepare import gh, api, check_head, check_run, verify_published_release, publish_catalog

YEARS=range(2024,2028)
LIMIT=64*1024*1024
TOTAL=128*1024*1024

def collect_folder_alpha(p,output):
    check_run(p,allow_current_in_progress=True)
    require(not output.exists(),"Fresh output required")
    output.mkdir(parents=True)
    assets=output/"assets"/"Alpha"
    assets.mkdir(parents=True)
    baseline=json.loads(Path("tools/update2/ceiling-folder/baseline.json").read_text(encoding="utf-8"))
    require(baseline["next"]==p["version"] and baseline["loaderVersion"]==p["loaderVersion"],"Folder-source baseline/version mismatch")
    for year in YEARS:
        source=output/"source"/str(year)
        source.mkdir(parents=True)
        artifact=f"{p['product']}-{p['version']}-Update21-Folder-Revit{year}"
        gh("run","download",p["run"],"--repo",p["repository"],"--name",artifact,"--dir",source)
        report=read(source/"REPORT.txt",4096).decode("ascii").splitlines()
        require(len(report)==3 and report[0]=="Alpha acceptance only; not Stable.","Folder artifact report")
        require(report[1]==f"Source={p['commit']}; Baseline={baseline['commit']}; Revit={year}; Version={p['version']}","Folder artifact provenance")
        require(report[2]==f"Use Folder source and select the extracted kit root. Requires exact Update 2.1 {baseline['version']} Alpha seed. No live Revit execution.","Folder artifact scope")
        root=source/p["product"]/"Alpha"/("Revit"+str(year))
        version_dir=root/p["version"]
        stem=f"{p['product']}-v{p['version']}-Revit{year}"
        archive=read(version_dir/(stem+".zip"))
        descriptor=read(version_dir/(stem+"-release.txt"),4096)
        require(read(root/"latest.txt",4096)==descriptor,"Folder latest pointer differs from immutable version descriptor")
        rows=descriptor.decode("ascii").splitlines()
        require(len(rows)==4 and rows[:3]==["WFAS-UPDATE-2-RELEASE-1","v"+p["version"]+"-alpha",p["commit"]],"Folder release descriptor provenance")
        identity=rows[3].split("|")
        require(len(identity)==10 and identity[:4]==[p["product"],str(year),p["version"],"Alpha"] and identity[-1]==str(p["contract"]),"Folder release identity")
        require(sha(archive)==identity[4],"Folder archive digest")
        paths={"bootstrap/"+p["bootstrap"]+".dll","version/"+p["loader"]+".dll","version/"+p["core"]+".dll",p["addin"]}
        with zipfile.ZipFile(io.BytesIO(archive)) as z:
            infos=z.infolist()
            require(len(infos)==len(paths)+1 and set(z.namelist())==paths|{"SHA256SUMS.txt"},"Update ZIP allowlist")
            require(z.testzip() is None,"Update ZIP CRC")
            require(all(0<i.file_size<=LIMIT and not i.is_dir() for i in infos),"Update ZIP entry size/type")
            require(sum(i.file_size for i in infos)<=TOTAL,"Update ZIP expanded size")
            payload={name:z.read(name) for name in paths}
            manifest="".join(sha(payload[k])+"|"+k+"\n" for k in sorted(paths)).encode("ascii")
            require(z.read("SHA256SUMS.txt")==manifest,"Update ZIP canonical manifest")
        dependency=sha((sha(payload[p["addin"]])+"|"+p["addin"]+"\n").encode("ascii"))
        require([sha(payload["version/"+p["loader"]+".dll"]),sha(payload["version/"+p["core"]+".dll"]),dependency,sha(payload["bootstrap/"+p["bootstrap"]+".dll"]) ]==identity[5:9],"Update ZIP DLL identity")
        pe=output/"pe"/str(year)
        for rel,name,version in [
            ("bootstrap/"+p["bootstrap"]+".dll",p["bootstrap"],p["bootstrapVersion"]),
            ("version/"+p["loader"]+".dll",p["loader"],p["loaderVersion"]+".0"),
            ("version/"+p["core"]+".dll",p["core"],p["version"]+".0")
        ]:
            target=pe/(name+".dll")
            target.parent.mkdir(parents=True,exist_ok=True)
            target.write_bytes(payload[rel])
            subprocess.run(["pwsh","-NoProfile","-File",str(Path(__file__).with_name("check-assembly.ps1")),str(target),name,version],check=True)
        shutil.copyfile(version_dir/(stem+".zip"),assets/(stem+".zip"))
        shutil.copyfile(version_dir/(stem+"-release.txt"),assets/(stem+"-release.txt"))
    files=sorted(assets.iterdir())
    require(len(files)==8,"Expected exactly eight year-specific release assets")
    (assets/"SHA256SUMS.txt").write_text("".join(sha(read(x))+"  "+x.name+"\n" for x in files),encoding="ascii")
    return assets

def main():
    parser=argparse.ArgumentParser()
    parser.add_argument("--run",type=int,required=True)
    parser.add_argument("--output",type=Path,required=True)
    args=parser.parse_args()
    p=json.loads(Path("tools/update2/release/product.json").read_text(encoding="utf-8"))
    require(os.environ.get("GITHUB_REPOSITORY")==p["repository"],"Wrong product repository")
    require(os.environ.get("GITHUB_EVENT_NAME")=="push" and os.environ.get("GITHUB_REF_NAME")=="alpha" and os.environ.get("GITHUB_REF")=="refs/heads/alpha","Alpha publication is only allowed from a push to Alpha")
    require(args.run==int(os.environ["GITHUB_RUN_ID"]),"Current workflow run required")
    p["commit"]=os.environ["GITHUB_SHA"]
    p["run"]=args.run
    p["version"]=Path("VERSION.txt").read_text(encoding="utf-8-sig").strip()
    p["loaderVersion"]=Path("src/Loader/VERSION.txt").read_text(encoding="utf-8-sig").strip()
    require(all(re.fullmatch(r"\d+\.\d+\.\d+",p[k]) for k in ("version","loaderVersion")),"Invalid version")
    check_head(p,"alpha")
    assets=collect_folder_alpha(p,args.output)
    check_head(p,"alpha")
    tag="v"+p["version"]+"-alpha"
    try:
        existing=api(p["repository"],"releases/tags/"+tag)
    except subprocess.CalledProcessError:
        existing=None
    if existing is None:
        refs=gh("api","--paginate",f"repos/{p['repository']}/git/matching-refs/tags/{tag}","--jq",".[].ref").splitlines()
        require("refs/tags/"+tag not in refs,"Alpha tag already exists without a matching release")
        command=["release","create",tag,"--repo",p["repository"],"--target",p["commit"],"--prerelease",
                 "--title",p["product"]+" "+p["version"]+" Alpha",
                 "--notes",f"WFAS Update 2.1 Alpha test update. Exact source commit {p['commit']}; successful four-year CI run {p['run']}. Live Revit acceptance is pending. Not Stable. Installation requires explicit user approval in WFAS Update."]
        command += [str(x) for x in sorted(assets.iterdir())]
        gh(*command)
    verify_published_release(p,tag,assets)
    publish_catalog(p,assets)
    print("PASS: PBCord Alpha release and WFAS Update catalog published for Revit 2024–2027.")

if __name__=="__main__":
    main()
