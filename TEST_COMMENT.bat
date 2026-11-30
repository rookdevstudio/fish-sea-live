@echo off
powershell -NoProfile -Command "$body = @{name='Arun';userId='demo-arun';message='hello'} | ConvertTo-Json -Compress; Invoke-RestMethod -Uri 'http://127.0.0.1:8778/test' -Method Post -ContentType 'application/json' -Body $body | ConvertTo-Json"
pause
