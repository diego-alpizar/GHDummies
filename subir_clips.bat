@echo off
chcp 65001 >nul
cd /d "%~dp0"
echo ==========================================
echo   GHDummies - Subir clips (Alvaro)
echo ==========================================
echo.
echo 1/3 Bajando lo ultimo de Diego...
git pull || goto error
echo.
echo 2/3 Preparando SOLO scripts/ y clips/...
git add scripts clips
git diff --cached --quiet && (echo No hay cambios nuevos en scripts/ ni clips/. Nada que subir. & pause & exit /b)
git diff --cached --stat
echo.
set "MSG="
set /p MSG=Escribe en pocas palabras que cambiaste (ej. Clips Circle y Construct Point): 
if "%MSG%"=="" set "MSG=Clips actualizados"
git commit -m "%MSG%" || goto error
echo.
echo 3/3 Subiendo a GitHub...
git push || goto error
echo.
echo LISTO. Avisale a Diego por WhatsApp que subiste clips.
pause
exit /b

:error
echo.
echo ALGO SALIO MAL. No toques nada: copia todo este texto y pasaselo a Claude.
pause
exit /b 1
