$ErrorActionPreference = 'Stop'
$projectRoot = Split-Path $PSScriptRoot -Parent
$testProject = Join-Path $projectRoot 'TheCafePOS_WPF/TheCafePOS.UnitTests/TheCafePOS.UnitTests.csproj'
$results = Join-Path $projectRoot 'artifacts/unit-tests'
# Lab3 unit tests (Lab2 test cases) with statement and branch coverage from coverlet (Cobertura XML).
dotnet test $testProject -c Release --results-directory $results --collect:"XPlat Code Coverage" `
    --logger "trx;LogFileName=UnitTests.trx" --logger "html;LogFileName=UnitTests.html" --logger "console;verbosity=normal"
$code = $LASTEXITCODE

# Print the coverage figures so they show in the CI log: the whole app, and the functions the unit tests target.
$report = Get-ChildItem $results -Recurse -Filter 'coverage.cobertura.xml' | Sort-Object LastWriteTime | Select-Object -Last 1
if ($report) {
    Copy-Item $report.FullName (Join-Path $results 'coverage.cobertura.xml') -Force
    [xml]$xml = Get-Content $report.FullName
    $root = $xml.coverage
    'Coverage (whole app): statement {0:P1} ({1}/{2} lines), branch {3:P1} ({4}/{5})' -f `
        [double]$root.'line-rate', $root.'lines-covered', $root.'lines-valid', [double]$root.'branch-rate', $root.'branches-covered', $root.'branches-valid'
    $targets = @(
        @{ Class = 'TheCafePOS_WPF.Services.AuthService'; Method = 'Login' },
        @{ Class = 'TheCafePOS_WPF.Core.CashAmount'; Method = 'TryParse' },
        @{ Class = 'TheCafePOS_WPF.Services.OrderConfigurationService'; Method = 'Create' },
        @{ Class = 'TheCafePOS_WPF.Services.DataStoreService'; Method = 'UpdateStock' },
        @{ Class = 'TheCafePOS_WPF.Services.DataStoreService'; Method = 'ValidateCheckoutCart' },
        @{ Class = 'TheCafePOS_WPF.Services.ReportService'; Method = 'Build' }
    )
    foreach ($t in $targets) {
        foreach ($m in $xml.SelectNodes("//class[@name='$($t.Class)']/methods/method[@name='$($t.Method)']")) {
            'Coverage {0}.{1}{2}: statement {3:P1}, branch {4:P1}' -f $t.Class.Split('.')[-1], $m.name, $m.signature, [double]$m.'line-rate', [double]$m.'branch-rate'
        }
    }
}
exit $code
