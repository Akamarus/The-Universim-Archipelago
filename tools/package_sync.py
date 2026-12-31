from pathlib import Path
from zipfile import ZipFile, ZIP_DEFLATED
import sys
w=Path(__file__).resolve().parents[1]/'world/the_universim'
with ZipFile(sys.argv[1],'w',ZIP_DEFLATED) as z:
 for f in sorted(w.rglob('*')):
  if f.is_file() and f.suffix in ('.py','.md','.json') and f.name not in ('catalog.json','catalog.schema.json','catalog_validation.py') and 'test' not in f.parts:
   z.write(f,f.relative_to(w.parent).as_posix())
