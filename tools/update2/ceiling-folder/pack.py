"""CI only. Produce a folder-source Alpha update from an exact, version-pinned Update 2.1 baseline artifact."""
import argparse, io, json, os, sys, zipfile
from pathlib import Path
sys.path.insert(0,str(Path(__file__).resolve().parents[1]/"release"))
from audit import read, require, sha
sys.path.insert(0,str(Path(__file__).resolve().parents[1]))
from update2_package import produce

def main():
    parser=argparse.ArgumentParser()
    parser.add_argument("--year",type=int,choices=range(2024,2028),required=True)
    parser.add_argument("--core",type=Path,required=True)
    parser.add_argument("--baseline-config",type=Path,default=Path("tools/update2/ceiling-folder/baseline.json"))
    parser.add_argument("--work-root",type=Path,default=Path("ceiling-folder-work"))
    args=parser.parse_args()
    cfg=json.loads(args.baseline_config.read_text(encoding="utf-8-sig"))
    require(os.environ["GITHUB_REPOSITORY"]==cfg["repository"],"Wrong repository")
    require(Path("VERSION.txt").read_text(encoding="utf-8-sig").strip()==cfg["next"],"Wrong version")
    require(Path("src/Loader/VERSION.txt").read_text(encoding="utf-8-sig").strip()==cfg["loaderVersion"],"Loader version changed")
    root=args.work_root/"input"/"PBCord"/"Alpha"/("Revit"+str(args.year))
    stem=f"PBCord-v{cfg['version']}-Revit{args.year}"
    archive=read(root/cfg["version"]/(stem+".zip"))
    desc=read(root/cfg["version"]/(stem+"-release.txt"),4096)
    require(read(root/"latest.txt",4096)==desc,"Baseline latest pointer mismatch")
    lines=desc.decode("ascii").splitlines()
    require(len(lines)==4 and lines[:3]==["WFAS-UPDATE-2-RELEASE-1","v"+cfg["version"]+"-alpha",cfg["commit"]],"Baseline descriptor provenance")
    identity=lines[3].split("|")
    require(len(identity)==10 and identity[:4]==["PBCord",str(args.year),cfg["version"],"Alpha"] and identity[4]==sha(archive) and identity[-1]=="2","Baseline identity")
    bp,lp,cp,addin="bootstrap/PBCord.Bootstrap.dll","version/PBCord.Loader.dll","version/PBCord.dll","PBCord.addin"
    paths={bp,lp,cp,addin}
    with zipfile.ZipFile(io.BytesIO(archive)) as z:
        require(len(z.infolist())==5 and set(z.namelist())==paths|{"SHA256SUMS.txt"},"Baseline ZIP allowlist")
        require(all(0<i.file_size<=64*1024*1024 for i in z.infolist()) and sum(i.file_size for i in z.infolist())<=128*1024*1024,"Baseline sizes")
        data={name:z.read(name) for name in paths}
        manifest="".join(sha(data[k])+"|"+k+"\n" for k in sorted(paths)).encode("ascii")
        require(z.read("SHA256SUMS.txt")==manifest,"Baseline manifest")
    dependency=sha((sha(data[addin])+"|"+addin+"\n").encode("ascii"))
    require([sha(data[lp]),sha(data[cp]),dependency,sha(data[bp])]==identity[5:9],"Baseline DLL identity")
    new_core=read(args.core)
    require(sha(new_core)!=sha(data[cp]),"Core unchanged")
    baseline_dir=args.work_root/"baseline"
    stage=args.work_root/"stage"
    output=args.work_root/"output"
    baseline_dir.mkdir(parents=True)
    stage.mkdir(parents=True)
    (baseline_dir/"seed.zip").write_bytes(archive)
    (baseline_dir/"seed-release.txt").write_bytes(desc)
    for name,payload in data.items():
        dest=stage/name
        dest.parent.mkdir(parents=True,exist_ok=True)
        dest.write_bytes(payload)
    produce(stage,output,"PBCord",args.year,cfg["next"],"Alpha",os.environ["GITHUB_SHA"],2,bp,lp,cp,addin)
    print(f"PASS exact {cfg['version']} Update 2.1 seed; Bootstrap, Loader and addin copied byte-for-byte")
if __name__=="__main__":
    main()
