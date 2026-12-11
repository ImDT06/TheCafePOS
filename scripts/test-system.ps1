$ErrorActionPreference = 'Stop'
$projectRoot = Split-Path $PSScriptRoot -Parent
$testProject = Join-Path $projectRoot 'TheCafePOS_WPF/TheCafePOS.SystemTests/TheCafePOS.SystemTests.csproj'
$results = Join-Path $projectRoot 'artifacts/system-tests'
# Lab4 system test cases from Lab1_POS v1.3, run through the app's services over temporary databases.
dotnet test $testProject -c Release --results-directory $results `
    --logger "trx;LogFileName=SystemTests.trx" --logger "html;LogFileName=SystemTests.html" --logger "console;verbosity=normal"
exit $LASTEXITCODE
