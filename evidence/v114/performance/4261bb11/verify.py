"""Verify a V1.1.4 D10 raw data bundle. Uses only Python's standard library."""
import argparse
import csv
from decimal import Decimal
from hashlib import sha256
import io
import json
from pathlib import Path
import re

GROUPS=("historical-1x","full-4x","isolated-1x","isolated-4x","A1","C","A2")
COLUMNS=["frame","focused","wall_ms","timing_stamp","cpu_ms","gpu_ms"]
DIFFERENCES={"fullAgainstHistorical":("full-4x","historical-1x"),
             "isolatedAgainstHistorical":("isolated-4x","historical-1x"),
             "isolatedAA":("isolated-4x","isolated-1x"),
             "candidateMinusA1":("C","A1"),"candidateMinusA2":("C","A2"),"A2MinusA1":("A2","A1")}

def require(ok,why):
    if not ok: raise ValueError(why)

def sample(raw):
    stream=io.StringIO(raw.decode("utf-8-sig"),newline="")
    reader=csv.DictReader(stream)
    require(reader.fieldnames==COLUMNS,"unexpected CSV columns")
    rows=list(reader)
    require(len(rows)==360,"expected 360 measured frames")
    wall=[];positive={"cpu_ms":0,"gpu_ms":0}
    for n,r in enumerate(rows):
        require(set(r)==set(COLUMNS) and all(isinstance(v,str) for v in r.values()),"missing/additional CSV data")
        require(int(r["frame"])==n and r["focused"]=="1","frame order/focus")
        require(int(r["timing_stamp"])>=0,"invalid FrameTiming timestamp")
        for key in ("wall_ms","cpu_ms","gpu_ms"):
            value=Decimal(r[key])
            require(value.is_finite() and value>=0,"invalid "+key)
            if key=="wall_ms":
                require(value>0,"non-positive wall interval")
                wall.append(value)
            else: positive[key]+=int(value>0)
    wall.sort()
    return {"frames":len(wall),"medianMs":format(wall[179],".6f"),"p95Ms":format(wall[341],".6f"),
            "positiveCpuFrames":positive["cpu_ms"],"positiveGpuFrames":positive["gpu_ms"]}

def comparisons(groups):
    result={}
    for label,(right,left) in DIFFERENCES.items():
        delta=Decimal(groups[right]["medianMs"])-Decimal(groups[left]["medianMs"])
        result[label]={"subtract":[right,left],"deltaMs":format(delta,".6f")}
        if label!="A2MinusA1":result[label]["withinPointFiveMs"]=delta<=Decimal("0.5")
    return result

def verify(folder):
    m=json.loads((folder/"manifest.json").read_bytes())
    require(m["schema"]=="dice-v114-d10-raw-1" and list(m["groups"])==list(GROUPS),"wrong D10 group inventory")
    require(m["kind"] in ("formal-freeze","pilot-mixed-sources"),"unknown bundle scope")
    paths=set()
    for key,row in m["groups"].items():
        digest=row["sha256"]
        require(re.fullmatch("[0-9a-f]{64}",digest) and row["csv"]=="csv/"+digest+".csv","invalid CSV reference")
        path=folder/row["csv"];raw=path.read_bytes();paths.add(path.name)
        require(sha256(raw).hexdigest()==digest and len(raw)==row["bytes"],key+" byte hash or length changed")
        require(all(row[k]==v for k,v in sample(raw).items()),key+" timing differs from raw")
        require(re.fullmatch("[0-9a-f]{40}",row["sourceCommit"]) and row["window"]==[1920,1080],key+" source/window")
        require(row["warmupFrames"]==120 and row["cpu"] and row["gpu"] and row["driver"] and row["api"],key+" hardware")
    require(sorted(p.name for p in (folder/"csv").iterdir())==sorted(paths),"unreferenced/missing raw file")
    require(m["distinctCsv"]==len(paths) and m["groupFrameObservations"]==len(GROUPS)*360,"wrong counts")
    require(m["comparisons"]==comparisons(m["groups"]),"stored pair does not match raw P50")
    privacy=re.compile(r"(?:[A-Za-z]:[\\/]|/(?:home|Users)/|\\\\[A-Za-z])")
    require(not privacy.search(json.dumps(m,ensure_ascii=False)),"absolute local path in manifest")
    if m["kind"]=="formal-freeze":
        require(all(m["groups"][k]["sourceCommit"]==m["candidateSource"] for k in ("full-4x","isolated-1x","isolated-4x","C")),
                "mixed official candidate sources")
        require(m["qualificationSha256"] and len(m["qualificationSha256"])==64,"missing frozen qualification")
    return m

if __name__=="__main__":
    p=argparse.ArgumentParser(description=__doc__);p.add_argument("folder",type=Path,nargs="?",default=Path(__file__).resolve().parent)
    m=verify(p.parse_args().folder);print(m["kind"],len(m["groups"]),"groups,",m["distinctCsv"],"unique files, all original CSV bytes / P50 / P95 verified")
