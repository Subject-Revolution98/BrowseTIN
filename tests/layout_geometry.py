"""Independent arithmetic check mirroring LayoutPage; not a WinForms rendering test."""
from itertools import product
from math import trunc
n=0; failed=[]
for W,H in product([680,700,768,799,900,919,920,1024,1280,1366,1440,1920,2560], [530,531,600,650,720,830,900,1080,1440]):
 for art,links,greet,clock,focus,notes in product([False,True],repeat=6):
  header=96; room=H-header; available=room-(322 if links else 210)
  logo=max(80,min(364,available,int(room*.424))) if art else 0
  side=0
  if greet or clock: side=(160 if W<920 else 238)+44
  if focus or notes: side=max(side,182)
  limit=max(1,W-2*side-12)
  if side>0: logo=min(logo,int(limit/2.14))
  block=logo+76+58+(114 if links else 0)
  search=header+trunc((room-block)/2)+logo+76-min(34,max(0,trunc((room-block)/5)))
  bottom=header
  if clock or greet: bottom=max(bottom,header+22+(36 if clock else 0)+(27 if greet else 0))
  if notes or focus: bottom=max(bottom,header+22+(42 if notes else 0)+(34 if focus else 0))
  if bottom>header:search=max(search,bottom+8+76)
  search=min(search,H-(222 if links else 132))
  q=search+(78 if H<620 else 90)
  checks=[search-76-logo>=header, (not links or q+81 < H-50), search+58 < H-50, (bottom==header or search-76>=bottom+8), (not side or logo*2.14<=limit+.01)]
  if not all(checks):failed.append((W,H,art,links,greet,clock,focus,notes,logo,search,checks))
  n+=1
print(f"Geometry: {n} combinations; {len(failed)} failures")
print(failed[:10])
assert not failed
