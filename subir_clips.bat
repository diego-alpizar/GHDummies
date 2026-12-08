@echo off
chcp 65001 >nul
cd /d "%~dp0"
echo ==========================================
echo   GHDummies - Subir cambios de Alvaro
echo ==========================================
echo.
echo 1/3 Bajando lo ultimo de Diego...
git pull || goto error
echo.
echo 2/3 Preparando SOLO scripts/, clips/ y Features/F5_Sequence/...
if not exist "Features\F5_Sequence" mkdir "Features\F5_Sequence"
git add scripts clips Features/F5_Sequence
git diff --cached --quiet && (echo No hay cambios nuevos en tus carpetas. Nada que subir. & pause & exit /b)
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
echo LISTO. Avisale a Diego por WhatsApp que subiste cambios.
pause
exit /b

:error
echo.
echo ALGO SALIO MAL. No toques nada: copia todo este texto y pasaselo a Claude.
pause
exit /b 1
