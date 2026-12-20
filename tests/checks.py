from pathlib import Path
from tempfile import TemporaryDirectory
import shutil, subprocess, sys

game = Path(sys.argv[1]).resolve()
for exe, fix, debug in [
    ('RequiemGlide.exe', 0, 0), ('RequiemGlide.exe', 0, 1),
    ('RequiemGlide.exe', 1, 0), ('RequiemGlide.exe', 1, 1),
    ('RequiemGlide.exe', 1, 'blocked'), ('RequiemGlide.exe', None, 0),
    ('D3D.exe', 1, 0), ('D3D.exe', 1, 1)
]:
    with TemporaryDirectory(dir='.') as tmp:
        d = Path(tmp).resolve()
        shutil.copy2('test.exe', d)
        if fix is not None:
            (d/'reqfix.ini').write_text(f'[Engine]\nMouseBudget={fix}\n')
        log = d/'reqfix_mouse.log'
        if debug:
            (d/'reqfix_debug.txt').touch()
        if debug == 'blocked':
            log.mkdir()
        enabled = int(exe=='RequiemGlide.exe' and fix==1)
        logging = int(debug==1)
        subprocess.run([d/'test.exe',game/exe,str(enabled),str(logging),str(int(exe!='D3D.exe'))],cwd=d,check=True,timeout=12,
                       stdout=subprocess.DEVNULL)
        assert log.is_file()==bool(logging)
        if not debug:
            assert not log.exists()
        elif logging:
            expected = f'peek=1 budget={enabled}' if exe!='D3D.exe' else 'unverified executable'
            assert expected in log.read_text()
        print(f'PASS {exe} MouseBudget={fix} debug={debug} -> active={enabled} log={logging}')
