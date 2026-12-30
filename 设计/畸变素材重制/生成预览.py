from pathlib import Path
import base64,csv,json
folder=Path(__file__).resolve().parent
root=folder.parents[1]
tex=root/'modbuild/DredgeFishing/EmbeddedAssets/Textures'
def png(p):
 return 'data:image/png;base64,'+base64.b64encode(p.read_bytes()).decode()
fish=list(csv.reader((folder/'逐鱼掉落表.csv').read_text(encoding='utf-8-sig').splitlines()))[1:]
stories=(folder/'物品详情.csv').read_text(encoding='utf-8-sig')
info={n:[a,b] for t,n,a,b in list(csv.reader(stories.splitlines()))[1:]}
assert len(info)==154 and len(fish)==133
pics={r[1]:png(tex/'Items'/(r[11]+'.png')) for r in fish}
for k,v in {'行商':'UI/merchant_icon','手册':'Items/dredge_forge_guide','旧日封箱':'Items/dredge_old_sealed_box','活体触须开锁器':'Items/dredge_craft_tendril_lockpick','眠者鳞盾':'Items/dredge_craft_sleeper_shield','渊底王冠':'Items/dredge_craft_abyss_crown'}.items():pics[k]=png(tex/(v+'.png'))
pics['machines']=png(next((root/'深空暗涌v348新图/ChatGPT原图').glob('04_*.png')))
recipes=[["潮窗万花筒","观测 覆膜","透过薄膜看海底幻景。"],["咬合裁纸刀","切割 支撑","合盖时刀刃自动收回。"],["自行收线匣","牵引 传动","轻碰匣盖，自动收线。"],["掌心潮灯","黏合 供能","凝胶里悬着一粒灯芯。"],["窥客门铃","观测 传动","门外来人，镜眼便敲铃。"],["沉船影戏屏","覆膜 支撑","迎光可见海怪剪影。"],["水手解网扣","切割 牵引","拉动细索，割开缠网。"],["雨声标本袋","黏合 覆膜","轻摇时能听到雨声。"],["眠者鳞盾","105 116 45","典藏品，可出售。"],["渊底王冠","127 133 19","典藏品，可出售。"],["八口缚潮弩","25 35 21","首次脱钩时拉回猎物。每场限一次，共 3 发。"],["霜花喷枪","3 85 110","让一条鱼保鲜两夜，不能叠加。共 3 发。"],["颤音裂齿锯","47 132 22","手动宰杀时，基础价不超过 45 的主材多取一件。共 3 次。"],["双首电矛","129 31 42","钓鱼时让目标停住 2 秒。每场限一次，共 4 次。"],["活体触须开锁器","35 74 120","打开上锁的容器或海底宝箱。共 5 次。"],["百眼探针","130 124 121","抛竿前查看可能钓到的鱼种。共 3 次。"],["旧日封箱","压箱","双击或右键使用。也可整箱卖给周二上门的巴洛。"]]
for i,(n,req,_) in enumerate(recipes[:16]):
 for key in req.split():
  if key.isdecimal():assert n in fish[int(key)-1][10]
  else:assert all(n in r[10] for r in fish if r[4]==key)
template=(folder/'版式.txt').read_text(encoding='utf-8')
for b,name in [(0,'畸变取材图鉴'),(1,'渊骸行商造物手册')]:
 h=template.replace('HTML_TITLE',name).replace('BOOK_MODE',str(b)).replace('DATA_HERE',json.dumps([fish,recipes,info,pics],ensure_ascii=False,separators=(',',':')))
 (folder/(name+'.html')).write_text(h,encoding='utf8')
