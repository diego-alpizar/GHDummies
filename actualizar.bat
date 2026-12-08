@echo off
chcp 65001 >nul
cd /d "%~dp0"
echo ==========================================
echo   GHDummies - Actualizar y compilar (Diego)
echo ==========================================
echo.
echo IMPORTANTE: cierra Rhino antes de seguir.
echo (Si Rhino esta abierto, el .gha esta bloqueado y no se puede reemplazar.)
pause
echo.
echo 1/2 Bajando lo ultimo (clips de Alvaro, etc.)...
git pull || goto error
echo.
echo 2/2 Compilando (copia tambien clips y suggestions.json junto al .gha)...
dotnet build || goto error
echo.
echo LISTO. Abre Rhino y Grasshopper para probar.
pause
exit /b

:error
echo.
echo ALGO SALIO MAL. Copia todo este texto y pasaselo a Claude Code.
pause
exit /b 1
