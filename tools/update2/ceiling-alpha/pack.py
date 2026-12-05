"""Build a review-only Core update against the exact published 0.7.4 Alpha bytes."""
import argparse, io, json, os, sys, zipfile
from pathlib import Path
sys.path.insert(0,str(Path(__file__).resolve().parents[1]/"release"))
from audit import read, require, sha
sys.path.insert(0,str(Path(__file__).resolve().parents[1]))
from update2_package import produce

def main():
    ap=argparse.ArgumentParser()
    ap.add_argument("--year",type=int,choices=range(2024,2028),required=True)
    ap.add_argument("--core",type=Path,required=True)
    a=ap.parse_args()
    cfg=json.loads(Path(__file__).with_name("baseline.json").read_text())
    require(os.environ["GITHUB_REPOSITORY"]==cfg["repository"],"Wrong repository")
    require(Path("VERSION.txt").read_text().strip()==cfg["next"],"Wrong version")
    require(Path("src/Loader/VERSION.txt").read_text().strip()==cfg["loaderVersion"],"Loader version changed")
    stem=f"PBCord-v{cfg['version']}-Revit{a.year}"
    inp=Path("ceiling-alpha-input")
    archive=read(inp/(stem+".zip"))
    desc=read(inp/(stem+"-release.txt"),4096)
    pin=cfg["assets"][str(a.year)]
    require(sha(archive)==pin["zip"] and sha(desc)==pin["descriptor"],"Published baseline bytes differ from reviewed SHA256")
    lines=desc.decode("ascii").splitlines()
    require(len(lines)==4 and lines[:3]==["WFAS-UPDATE-2-RELEASE-1",cfg["tag"],cfg["commit"]],"Baseline descriptor provenance")
    identity=lines[3].split("|")
    require(len(identity)==10 and identity[:5]==["PBCord",str(a.year),cfg["version"],"Alpha",pin["zip"]] and identity[-1]==str(cfg["contract"]),"Baseline identity")
    bp,lp,cp,addin="bootstrap/PBCord.Bootstrap.dll","version/PBCord.Loader.dll","version/PBCord.dll","PBCord.addin"
    paths={bp,lp,cp,addin}
    with zipfile.ZipFile(io.BytesIO(archive)) as z:
        require(len(z.infolist())==5 and set(z.namelist())==paths|{"SHA256SUMS.txt"},"Baseline ZIP allowlist")
        require(all(0<i.file_size<=64*1024*1024 for i in z.infolist()) and sum(i.file_size for i in z.infolist())<=128*1024*1024,"Baseline sizes")
        data={name:z.read(name) for name in paths}
        manifest="".join(sha(data[k])+"|"+k+"\n" for k in sorted(paths)).encode("ascii")
        require(z.read("SHA256SUMS.txt")==manifest,"Baseline manifest")
    require([sha(data[lp]),sha(data[cp]),sha((sha(data[addin])+"|"+addin+"\n").encode("ascii")),sha(data[bp])]==identity[5:9],"Baseline DLL identity")
    new_core=read(a.core)
    require(sha(new_core)!=sha(data[cp]),"Core unchanged")
    data[cp]=new_core
    baseline=Path("ceiling-alpha-baseline")
    stage=Path("ceiling-alpha-stage")
    baseline.mkdir();stage.mkdir()
    (baseline/"seed.zip").write_bytes(archive)
    (baseline/"seed-release.txt").write_bytes(desc)
    for name,payload in data.items():
        target=stage/name
        target.parent.mkdir(parents=True,exist_ok=True)
        target.write_bytes(payload)
    output=Path("ceiling-alpha-output")
    zip_path,descriptor=produce(stage,output,"PBCord",a.year,cfg["next"],"Alpha",os.environ["GITHUB_SHA"],cfg["contract"],bp,lp,cp,addin)
    (output/"SHA256SUMS-REVIEW.txt").write_text("".join(sha(p.read_bytes())+"  "+p.name+"\n" for p in (zip_path,descriptor)),encoding="ascii")
    print("PASS exact published baseline SHA256; original Bootstrap, Loader and addin copied byte-for-byte")
if __name__=="__main__":
    main()
