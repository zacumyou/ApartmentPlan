"""Prepare the two public downloads from a Release build, without local debug files."""
from pathlib import Path
import json
import shutil
import struct
import zipfile

root = Path(__file__).resolve().parents[1]
package = root / 'package'
version = json.loads((root / 'ui/mod.json').read_text(encoding='utf-8-sig'))['version']
content = root.parent / ('content-' + version)
if (package / 'LOCAL-DIAGNOSTICS-DO-NOT-PUBLISH.txt').exists():
    raise RuntimeError('Use a public build')
content.mkdir(exist_ok=False)
files = ['ApartmentPlan.dll', 'ApartmentPlan_win_x86_64.dll', 'ApartmentPlan.mjs',
         'ApartmentPlan.css', 'NOTICE.md', 'README.md', 'TRANSLATING.md']
for name in files:
    shutil.copyfile(package / name, content / name)
(content / 'lang').mkdir()
for f in (package / 'lang').glob('*.json'):
    shutil.copyfile(f, content / 'lang' / f.name)

# Burst writes the full temporary PDB path to its CodeView debug record.
# Keep the basename, GUID and age intact. Never move sections or touch code.
f = content / 'ApartmentPlan_win_x86_64.dll'
data = bytearray(f.read_bytes())
idx = data.find(b'RSDS')
if idx >= 0:
    pe = struct.unpack_from('<I', data, 60)[0]
    assert data[pe:pe+4] == b'PE\0\0' and data[pe+24:pe+26] == b'\x0b\x02'
    assert not any(data[pe+24+112+32:pe+24+112+40]), 'Signed file'
    assert not any(data[pe+24+64:pe+24+68]), 'Checksum present'
    kind, size, _, offset = struct.unpack_from('<IIII', data, idx-16)
    assert kind == 2 and offset == idx and idx + size <= len(data)
    start = idx+24
    end = data.index(0, start, idx+size)
    filename = b'ApartmentPlan_win_x86_64.pdb'
    assert data[start:end].endswith(filename)
    data[start:end] = filename.ljust(end-start, b'\0')
    f.write_bytes(data)
items = sorted(p for p in content.rglob('*') if p.is_file())
assert len(items)==29
for item in items:
    raw = item.read_bytes()
    for banned in ['C:\\Users\\','C:/Users/']:
        for encoding in ['utf8','utf-16-le']:
            assert banned.encode(encoding).lower() not in raw.lower(), (item,banned)
with zipfile.ZipFile(root.parent / ('ApartmentPlan-'+version+'.zip'), 'x', compression=zipfile.ZIP_DEFLATED) as out:
    for item in items:
        out.write(item,item.relative_to(content))
print('Packaged files:',len(items))
