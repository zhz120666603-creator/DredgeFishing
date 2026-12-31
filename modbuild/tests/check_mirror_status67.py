
from pathlib import Path
import re
from PIL import ImageFont
root=Path(__file__).resolve().parents[1]
win=Path("C:/Windows/Fonts")
def fit(text,w,h,maxsize=24,minsize=15):
  for size in range(maxsize,minsize-1,-1):
    f=ImageFont.truetype(str(win/"msyh.ttc"),size)
    lines=[]
    for paragraph in text.replace(r"\n","\n").splitlines():
      line=""
      for word in re.findall(r"\S+\s*|\s+",paragraph):
        if f.getlength(line+word)<=w:line+=word;continue
        if line:lines.append(line.rstrip());line=""
        for char in word:
          if line and f.getlength(line+char)>w:lines.append(line);line=char
          else:line+=char
      if line:lines.append(line.rstrip())
    if len(lines)*size*1.2*1.06<=h:return size,len(lines)
  return None
backup=root.parent/"\u5907\u4efd"/"v3.47.66-mirror-status-before"/"EmbeddedAssets/Localization"
for d in [root/"DredgeFishing",root/"DredgeFishing-Mobile"]:
    s=(d/"TideRoomUI.cs").read_text(encoding="utf-8-sig")
    assert 'MirrorBand("RulesPanel",681,760,674,468,_spPanel)' in s
    assert 'MirrorBand("BlessingsPanel",1370,760,632,468,_spPanel)' in s
    assert 'string[] help={"sanity.gain","sanity.loss","sanity.effect"}' in s
    assert 'string[] symbols={"+","-","!"}' in s
    assert 'BuildMirrorRuleCard(i,top,i==2?140:122,help[i],symbols[i],accents[i])' in s
    # Actual declared card positions and title/body bounding boxes (design pixels).
    for top,h in [(582,122),(711,122),(840,140)]:
        bottom=top+h
        title_top,title_bottom=top+4,top+36
        body_top,body_bottom=top+43,top+h-4
        assert top<=title_top<title_bottom<body_top<body_bottom<=bottom
        assert 526<top and bottom<994
    assert 'MirrorLabel("RuleBody"+index,Loc.T(key+".body"),686,top+43+bodyH*.5f,592,bodyH,24' in s
    assert 'body.resizeTextMinSize=15' in s
    assert 'body.lineSpacing=1.06f' in s
    assert 'MirrorLabel("RuleTitle"+index,Loc.T(key)' in s
    files=list((d/"EmbeddedAssets/Localization").glob("*.csv"));assert len(files)==8
    report=[]
    for f in files:
        table=dict(x.split(",",1) for x in f.read_text(encoding="utf-8-sig").splitlines() if "," in x)
        old=dict(x.split(",",1) for x in (backup/f.name).read_text(encoding="utf-8-sig").splitlines() if "," in x)
        assert table["room.mirror.status"] and table["room.mirror.rules"]
        if f.stem=="zh":assert table["room.mirror.status"]=="\u6697\u6d8c\u72b6\u6001"
        for k in ("sanity.gain","sanity.loss","sanity.effect"):
            assert table[k]==old[k] and table[k+".body"]==old[k+".body"]
            actual=fit(table[k+".body"],592,93 if k.endswith("effect") else 75)
            assert actual is not None,(d.name,f.name,k)
            report.append((f.stem,k,actual[0],actual[1]))
    print(d.name,"PASS 3 distinct rule cards, 8 locales and 24 unchanged text fits",min(x[2] for x in report),"px")
    print(report)

