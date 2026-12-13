@echo off
rem Demo uye hesabiyla giris yapar ve erisim anahtarini panoya kopyalar.
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0mcp-anahtar.ps1" %*
pause
