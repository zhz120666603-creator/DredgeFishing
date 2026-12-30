from pathlib import Path
pc=Path(__file__).resolve().parents[1]/'DredgeFishing'
def src(n,base=pc):return (base/(n+'.cs')).read_text('utf-8-sig')
for p,count in [(pc,2),(pc.with_name('DredgeFishing-Mobile'),1)]:
 tabs=src('CodexSideTabs',p)
 assert tabs.count('BuildTab(root,')==count and 'guide.open' not in tabs and 'GuideGift' not in tabs
 assert '=> ForgeGuide.Open();' in src('GuideGift',p)
 assert 'GuideGift.Id' in src('CodexBook',p)
 rt=src('FishExtraRuntime',p)
 assert 'GetBackDown' in rt and 'backFrame == Time.frameCount' in rt
 assert ('LeaderboardWindow' in rt)==(count==2)
 assert 'book.FlipTo' in rt and 'AchievementWindow.Scroll' in rt
 assert 'FishExtraRuntime.Ensure()' in tabs
lb=src('LeaderboardService')
assert 'int end = Limit;' in lb and 'Limit = 100;' in lb and 'DownloadTop(' in lb
assert 'LeaderboardService.Rows[LeaderboardService.First + i]' in src('LeaderboardWindow')
for cols,limit in ((1,100),(2,423)):
 for total in range(0,510):
  n=min(limit,total) if cols==1 else total
  last=max(0,((n+cols-1)//cols)*cols-8)
  seen=set()
  for first in range(0,last+1,cols):
   seen.update(range(first,min(n,first+8)))
  assert seen==set(range(n))
  assert last==0 or (n-last in (7,8))
print('PC/mobile book controls, standalone guide, wheel bounds 0..509 and top 100 passed (offline model)')
mob=pc.with_name('DredgeFishing-Mobile')
for source in [src("AchievementWindow",pc),src("AchievementWindow",mob),src("LeaderboardWindow")]:
 assert "prev_btn" not in source and "next_btn" not in source and "_rangeText.text" in source
assert "AddComponent<AchievementSwipe>" in src("AchievementWindow",mob) and "IDragHandler" in src("AchievementWindow",mob)
assert not list(mob.glob("Leaderboard*.cs"))
print("No paging buttons, mobile gesture handler and no mobile leaderboard verified.")
