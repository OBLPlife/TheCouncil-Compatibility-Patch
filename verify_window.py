"""Exercise only this installer in an empty temporary directory using window messages."""
import ctypes as c
import sys
import subprocess, shutil, tempfile, time
from pathlib import Path
from build import output_path, VERSION
from verify import files, fixture
import json
ENGLISH = '--english' in sys.argv
EXE = output_path(ENGLISH)
TITLE = ('The Council Compatibility Patch v' if ENGLISH else '议会兼容补丁 v') + VERSION
BUTTONS = ('Install', 'Restore') if ENGLISH else ('安装', '还原')
ROOT_ERROR = 'Place the patch in the game root folder' if ENGLISH else '游戏根目录'
U=c.WinDLL('user32')
H=c.c_void_p
ID=c.c_uint32
Callback=c.WINFUNCTYPE(c.c_int,H,H)
def label(win):
    b=c.create_unicode_buffer(1024)
    U.GetWindowTextW(H(win),b,len(b))
    return b.value
def winclass(win):
    b=c.create_unicode_buffer(128)
    U.GetClassNameW(H(win),b,len(b))
    return b.value
def windows(pid,parent=0):
    out={}
    @Callback
    def take(win,_):
        owner=ID()
        U.GetWindowThreadProcessId(H(win),c.byref(owner))
        if owner.value==pid:
            out[win]=label(win)
        return 1
    if parent:U.EnumChildWindows(H(parent),take,None)
    else:U.EnumWindows(take,None)
    return out
def wait(predicate):
    for _ in range(200):
        value=predicate()
        if value:return value
        time.sleep(.025)
    raise TimeoutError('installer window')
def click(hwnd):
    assert U.PostMessageW(H(hwnd),0x00f5,0,0)
def exercise():
    if not __debug__:
        raise RuntimeError('Run without -O.')
    events=[]
    with tempfile.TemporaryDirectory() as temp:
        folder=Path(temp)/"empty"
        folder.mkdir()
        good=Path(temp)/"valid"
        fixture(good)
        old=files(good)
        shutil.copyfile(EXE,folder/EXE.name)
        before=files(folder)
        si=subprocess.STARTUPINFO()
        si.dwFlags=subprocess.STARTF_USESHOWWINDOW
        si.wShowWindow=0
        proc=subprocess.Popen([folder/EXE.name],cwd=good,startupinfo=si)
        try:
            def find():
                return next((w for w,title in windows(proc.pid).items() if title==TITLE and winclass(w).startswith('WindowsForms')),None)
            main=wait(find)
            for action in BUTTONS:
                buttons=wait(lambda:{name:w for w,name in windows(proc.pid,main).items() if name in BUTTONS})
                assert len(buttons)==2 and files(folder)==before and find()==main
                click(buttons[action])
                dlg=wait(lambda: next((w for w in windows(proc.pid) if winclass(w)=='#32770'),None))
                items=wait(lambda:windows(proc.pid,dlg))
                message=next(v for v in items.values() if ROOT_ERROR in v and 'The Council.exe' in v)
                ok,=[w for w in items if winclass(w)=='Button']
                click(ok)
                wait(lambda:not U.IsWindow(H(dlg)) and U.IsWindowEnabled(H(main)))
                assert find()==main and all(U.IsWindowEnabled(H(w)) for w in buttons.values())
                assert files(folder)==before
                events.append(dict(button=action,result=message,main_retained=True,unchanged=True))
            U.PostMessageW(H(main),16,0,0)
            assert proc.wait(timeout=6)==0 and files(folder)==before
        finally:
            if proc.poll() is None:proc.terminate();proc.wait(timeout=6)
        assert old==files(good)
    print(json.dumps(events,ensure_ascii=False))
if __name__=='__main__':exercise()
