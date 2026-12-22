"""Build the x64 release installer locally. No downloads or game files required."""
import argparse
from pathlib import Path
import hashlib
import os
import re
import subprocess
import tempfile
import winreg

ROOT = Path(__file__).resolve().parent
VERSION = re.search(r'const string Version="(\d+\.\d+\.\d+)";',
                    (ROOT/'Shell.cs').read_text(encoding='utf-8')).group(1)
EXE_NAME = 'TheCouncil_compatibility_patch_v' + VERSION + '.exe'
EN_EXE_NAME = 'TheCouncil_compatibility_patch_v' + VERSION + '_EN.exe'


def output_path(english=False):
    return ROOT / 'dist' / (EN_EXE_NAME if english else EXE_NAME)


OUT = output_path()
SCRIPTS = ('timing.lua', 'input.lua', 'keyboard.lua')


def visual_studio():
    if os.environ.get('VSINSTALLDIR'):
        return Path(os.environ['VSINSTALLDIR'])
    tool = Path(os.environ['ProgramFiles(x86)']) / 'Microsoft Visual Studio/Installer/vswhere.exe'
    if not tool.is_file():
        raise RuntimeError('Install Visual Studio Build Tools or set VSINSTALLDIR.')
    selected = subprocess.check_output([
        tool, '-latest', '-products', '*', '-requires', 'Microsoft.VisualStudio.Component.VC.Tools.x86.x64',
        '-property', 'installationPath', '-utf8'
    ], encoding='utf-8-sig').strip()
    if not selected:
        raise RuntimeError('MSVC x64 tools were not found.')
    return Path(selected)


def windows_sdk():
    if os.environ.get('WindowsSdkDir'):
        return Path(os.environ['WindowsSdkDir'])
    with winreg.OpenKey(winreg.HKEY_LOCAL_MACHINE, r'SOFTWARE\Microsoft\Windows Kits\Installed Roots') as k:
        return Path(winreg.QueryValueEx(k, 'KitsRoot10')[0])


def choose(parent, preferred, marker):
    versions = [d for d in parent.iterdir()
                if re.fullmatch(r'\d+(?:\.\d+)+', d.name) and (d/marker).is_file()]
    if (parent/preferred/marker).is_file():
        return preferred
    if not versions:
        raise RuntimeError('Missing compiler / SDK components in ' + str(parent))
    return max(versions, key=lambda d: tuple(map(int, d.name.split('.')))).name


def compile_into(work, english=False):
    vs = visual_studio()
    base = vs/'VC/Tools/MSVC'
    vc = base/choose(base, '14.44.35207', 'bin/Hostx64/x64/cl.exe')
    sdk = windows_sdk()
    kit = choose(sdk/'Lib', '10.0.26100.0', 'um/x64/winmm.lib')
    cc = vc/'bin/Hostx64/x64'
    csc = vs/'MSBuild/Current/Bin/Roslyn/csc.exe'
    if not csc.is_file():
        raise RuntimeError('Install the MSBuild Roslyn C# compiler.')
    framework = Path(os.environ['WINDIR'])/'Microsoft.NET/Framework64/v4.0.30319'
    inc = [vc/'include'] + [sdk/'Include'/kit/n for n in ('shared', 'ucrt', 'um')]
    libs = [vc/'lib/x64'] + [sdk/'Lib'/kit/n/'x64' for n in ('um', 'ucrt')]
    print('MSVC', vc.name, 'Windows SDK', kit, 'Roslyn',
          subprocess.check_output([csc, '-version'], encoding='utf-8-sig').strip())
    subprocess.run([
        cc/'cl.exe', '/nologo', '/O2', '/GS', '/W4', '/WX', '/utf-8', '/c',
        *('/I'+str(p) for p in inc), ROOT/'timing.c', ROOT/'keyboard.c'
    ], cwd=work, check=True)
    subprocess.run([
        cc/'link.exe', '/nologo', '/DLL', '/NOENTRY', '/NODEFAULTLIB', '/MACHINE:X64',
        '/DYNAMICBASE', '/NXCOMPAT', '/HIGHENTROPYVA', '/BREPRO', '/OUT:CouncilTiming.dll',
        *('/LIBPATH:'+str(p) for p in libs), 'timing.obj', 'keyboard.obj', 'kernel32.lib',
        'winmm.lib', 'user32.lib'
    ], cwd=work, check=True)
    (work/'startup.lua').write_bytes(b'\r\n'.join((ROOT/n).read_bytes() for n in SCRIPTS))
    assemblies = ('mscorlib', 'System', 'System.Core', 'System.Windows.Forms', 'System.Drawing')
    subprocess.run([
        csc, '/nologo', '/noconfig', '/nostdlib+', '/deterministic+', '/optimize+', '/platform:x64',
        '/target:winexe', '/codepage:65001', *(['/define:ENGLISH'] if english else []), '/out:Setup.exe',
        *('/r:'+str(framework/(n+'.dll')) for n in assemblies),
        '/win32manifest:'+str(ROOT/'app.manifest'), '/resource:'+str(ROOT/'LICENSE')+',LICENSE',
        '/resource:CouncilTiming.dll,Timer', '/resource:startup.lua,Startup',
        ROOT/'Shell.cs', ROOT/'Installer.cs', ROOT/'PatchWindow.cs', ROOT/'CouncilArchive.cs'
    ], cwd=work, check=True)
    for name in ('CouncilTiming.dll', 'startup.lua', 'Setup.exe'):
        print(name, hashlib.sha256((work/name).read_bytes()).hexdigest())


def build(english=False):
    out = output_path(english)
    out.parent.mkdir(exist_ok=True)
    with tempfile.TemporaryDirectory(dir=ROOT) as folder:
        work = Path(folder)
        compile_into(work, english)
        (work/'Setup.exe').replace(out)
    print(out.name, out.stat().st_size)
    return out


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description='Build the The Council compatibility patch installer.')
    parser.add_argument('--english', action='store_true', help='Build the English-language installer.')
    args = parser.parse_args()
    build(args.english)
