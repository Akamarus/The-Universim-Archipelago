"""Create a separate UT 0.2.32 archive with the Universim-only reachability filter."""
from pathlib import Path
import sys,zipfile
src, dest = map(Path, sys.argv[1:])
if src.resolve() == dest.resolve():
    raise ValueError("Choose a different output archive")
with zipfile.ZipFile(src) as z,zipfile.ZipFile(dest,'w',zipfile.ZIP_DEFLATED) as out:
 if b'v0.2.32' not in z.read("tracker/__init__.py"): raise ValueError("Expected Universal Tracker 0.2.32")
 for n in z.namelist():
  b=z.read(n)
  if n=='tracker/TrackerCore.py':
   lines=b.decode().splitlines(True)
   count=0
   for i,line in enumerate(lines):
    if 'for temp_loc in self.multiworld.get_reachable_locations(' in line:
     indent=' '*(len(line)-len(line.lstrip())+4)
     lines[i]+=indent+'visible = getattr(self.multiworld.worlds[self.player_id], "universim_tracker_visible", None)\n'+indent+'if visible and not visible(temp_loc.address, self.missing_locations):\n'+indent+'    continue\n'
     count+=1
   assert count==2
   b=''.join(lines).encode()
   compile(b,n,'exec')
  out.writestr(n,b)
print('Scoped Universal Tracker integration packaged')
