"""Test the installer only in disposable synthetic directories. No game needed."""
import hashlib
import shutil
import sys
import struct
import subprocess
import tempfile
from pathlib import Path
from build import ROOT, SCRIPTS, output_path

OUT = output_path('--english' in sys.argv)

BASE = 'Data/Packages/Databases_PC_Main_'
CONTROL = 'data/dbtool/lua/controlmanager_0.lua'
SYNTHETIC = b'-- fixture\nif (not ControlManagerLua.IsInit) then\nControlManagerLua:Init()\nend\n'


def files(directory):
    return {p.relative_to(directory).as_posix(): hashlib.sha256(p.read_bytes()).hexdigest()
            for p in directory.rglob('*') if p.is_file()}


def pack(key, data):
    header = struct.pack('<II512s', 0x01439855, 1, b'./')
    return header + struct.pack('<IQ512s', len(data), 1044, key.encode()) + data


def fixture(directory):
    (directory/'Data/Packages').mkdir(parents=True)
    (directory/'The Council.exe').write_bytes(b'not executable')
    (directory/'packagelist').write_bytes(b'{}')
    (directory/(BASE+'0.cpk')).write_bytes(pack(CONTROL, SYNTHETIC))


def run(exe, cwd, *args):
    result = subprocess.run([exe, '/quiet', *args], cwd=cwd, timeout=20,
                            capture_output=True, creationflags=subprocess.CREATE_NO_WINDOW)
    return result.returncode


def test():
    if not __debug__:
        raise RuntimeError('Run without -O.')
    for previous in (0, 1, 2):
        with tempfile.TemporaryDirectory() as temp:
            root = Path(temp)
            a, b = root/'A', root/'B'
            fixture(a)
            for i in range(1, previous+1):
                (a/(BASE+str(i)+'.cpk')).write_bytes(pack('other_'+str(i), b'keep me'))
            exe = a/OUT.name
            shutil.copyfile(OUT, exe)
            shutil.copytree(a, b)
            outside = root/OUT.name
            shutil.copyfile(OUT, outside)
            before = files(root)
            saved = files(a)
            assert run(outside, a) != 0
            assert run(outside, a, '/restore') != 0
            assert run(exe, b, str(b)) != 0
            assert before == files(root)
            assert run(exe, b) == 0
            overlay = BASE+str(previous+1)+'.cpk'
            installed = files(a)
            assert set(installed)-set(saved) == {overlay, 'CouncilTiming.dll', 'CouncilTiming.state'}
            assert all(installed[k] == v for k,v in saved.items())
            assert files(b) == saved
            combined = b'\r\n'.join([SYNTHETIC]+[(ROOT/n).read_bytes() for n in SCRIPTS])
            assert (a/overlay).read_bytes() == pack(CONTROL, combined)
            assert (a/'CouncilTiming.dll').read_bytes().startswith(b'MZ')
            assert run(exe, b) == 0 and files(a) == installed
            conflict = a/overlay
            expected = conflict.read_bytes()
            conflict.write_bytes(expected+b'external edit')
            changed = files(root)
            assert run(exe, b, '/restore') != 0 and changed == files(root)
            conflict.write_bytes(expected)
            assert run(exe, b, '/restore') == 0 and before == files(root)
            assert run(exe, b, '/restore') == 0 and before == files(root)
            print('PASS, preceding overlays:', previous)


if __name__ == '__main__':
    test()
