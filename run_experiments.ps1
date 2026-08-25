Write-Host "Memulai Eksperimen Batch EGPO Pipeline..." -ForegroundColor Cyan

# Pindah ke direktori CLI pipeline
cd src\EGPO.Pipeline

Write-Host "`n[1/3] Mengeksekusi Mode: Baseline" -ForegroundColor Yellow
dotnet run -- Baseline
if ($LASTEXITCODE -ne 0) { Write-Error "Eksekusi Baseline gagal!"; exit $LASTEXITCODE }

Write-Host "`n[2/3] Mengeksekusi Mode: IG (Information Gain)" -ForegroundColor Yellow
dotnet run -- IG
if ($LASTEXITCODE -ne 0) { Write-Error "Eksekusi IG gagal!"; exit $LASTEXITCODE }

Write-Host "`n[3/3] Mengeksekusi Mode: IG+Prov (Information Gain + Provenance)" -ForegroundColor Yellow
dotnet run -- IG+Prov
if ($LASTEXITCODE -ne 0) { Write-Error "Eksekusi IG+Prov gagal!"; exit $LASTEXITCODE }

Write-Host "`nSemua eksperimen selesai dieksekusi! File metrik JSON tersimpan di folder experiments/results/" -ForegroundColor Green
cd ..\..
