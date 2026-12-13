"""İzole SQLite veritabanında bütün testleri gerçek sunucu üzerinde çalıştırır.
Önce dotnet build, ardından python tests/run_all.py. Ana demo verisine dokunmaz.
"""
import os, sys, time, tempfile, subprocess, pathlib, urllib.request, shutil
ROOT=pathlib.Path(__file__).resolve().parents[1]
DOTNET=os.environ.get('DOTNET_EXE',str(pathlib.Path.home()/'.dotnet10/dotnet.exe'))
if not pathlib.Path(DOTNET).exists(): DOTNET=shutil.which('dotnet') or DOTNET
PORT=os.environ.get('TEST_PORT','5098')
UI_PYTHON=os.environ.get('UI_PYTHON','C:/ProgramData/anaconda3/python.exe' if pathlib.Path('C:/ProgramData/anaconda3/python.exe').exists() else sys.executable)
with tempfile.TemporaryDirectory(prefix='patitakip-tests-',dir=os.environ.get('TMPDIR')) as scratch:
    logpath=pathlib.Path(scratch)/'server.log'
    with logpath.open('w',encoding='utf-8') as logfile:
        app=subprocess.Popen([DOTNET,str(ROOT/'bin/Debug/net10.0/PatiTakip.dll'),'--urls',f'http://localhost:{PORT}','--DatabasePath',str(pathlib.Path(scratch)/'test.db')],cwd=ROOT,stdout=logfile,stderr=subprocess.STDOUT)
        try:
            env={**os.environ,'PATI_URL':f'http://localhost:{PORT}'}
            for _ in range(100):
                if app.poll() is not None:raise RuntimeError('Uygulama kapanmış: '+logpath.read_text(encoding='utf-8',errors='replace'))
                try:
                    with urllib.request.urlopen(env['PATI_URL']+'/Account/Login',timeout=1): break
                except Exception:time.sleep(.25)
            else:raise RuntimeError('Sunucu başlatılamadı.')
            for script,exe in [('anonymous_navigation.py',sys.executable),('integration.py',sys.executable),('extended.py',sys.executable),('rules.py',sys.executable),('registration.py',sys.executable),('ui_smoke.py',UI_PYTHON),('visual_redesign.py',UI_PYTHON),('frontend_regression.py',UI_PYTHON)]:
                result=subprocess.run([exe,str(ROOT/'tests'/script)],cwd=ROOT,env=env)
                if result.returncode:raise RuntimeError(script+' başarısız.')
            print('ALL TESTS PASSED: isolated SQLite + real ASP.NET HTTP + real Chrome. Demo DB untouched.')
        except Exception:
            print(logpath.read_text(encoding='utf-8',errors='replace')[-18000:]);raise
        finally:
            app.terminate()
            try:app.wait(timeout=10)
            except subprocess.TimeoutExpired:app.kill();app.wait()
