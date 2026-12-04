from pathlib import Path
import hashlib, re, sys, zipfile, xml.etree.ElementTree as ET
root=Path(__file__).resolve().parents[1]
if not __debug__: raise RuntimeError("Package checks must not run with Python -O")
sys.path.insert(0,str(root/"tools"))
import package_worker
year=sys.argv[1]
assert year in {"2024","2025","2026","2027"}
version=(root/"VERSION.txt").read_text().strip()
name=f"PBCord_v{version}_Revit{year}.zip"
out=root/"ci-output"
archive=out/name
def sha(data): return hashlib.sha256(data).hexdigest()
outer=(out/"SHA256.txt").read_text(encoding="ascii").strip()
assert re.fullmatch(r"[a-fA-F0-9]{64}  "+re.escape(name),outer),"outer manifest"
assert outer.split()[0].lower()==sha(archive.read_bytes()),"outer SHA256"
expected={"PBCord/PBCord.dll","PBCord/PBCord.Loader.dll","PBCord.addin"}
pins={} if "--simple" in sys.argv[2:] else package_worker.embedded_pins(root/"src/Loader/PublicUpdate/MetadataWorkerPackage.cs","PBCord",year)
worker={"PBCord/MetadataWorker/"+n:h.lower() for n,h in pins.items()}
expected.update(worker)
with zipfile.ZipFile(archive) as z:
    names=[i.filename.replace("\\","/") for i in z.infolist() if not i.is_dir()]
    assert len(names)==len(set(names)) and set(names)==expected|{"SHA256SUMS.txt"},names
    assert z.testzip() is None,"ZIP CRC"
    assert all(not n.startswith("/") and ".." not in n.split("/") for n in names)
    data={i.filename.replace("\\","/"):z.read(i) for i in z.infolist() if not i.is_dir()}
    assert all(sha(data[n])==h for n,h in worker.items()),"worker approved hashes"
    seen=set()
    for line in data["SHA256SUMS.txt"].decode("ascii").splitlines():
        digest,raw=line.split("|")
        path=raw.replace("\\","/")
        assert path in expected and path not in seen and re.fullmatch("[a-fA-F0-9]{64}",digest),"inner manifest"
        assert sha(data[path])==digest.lower(),path
        seen.add(path)
    assert seen==expected,"missing inner hashes"
    doc=ET.fromstring(data["PBCord.addin"])
    entries=doc.findall("AddIn")
    assert len(entries)==1
    entry=entries[0]
    assert entry.findtext("AddInId").lower()=="9e82b65a-57a7-4dc3-8f2b-ff2e84e80b24"
    assert entry.findtext("FullClassName")=="PBCord.Loader.App"
    assert entry.findtext("Assembly").replace("\\","/")=="PBCord/PBCord.Loader.dll"
    assert all(data[p][:2]==b"MZ" for p in expected if p.endswith(".dll"))
print(f"PASS: {name}; ZIP CRC, exact contents, addin identity, outer and inner SHA256")
