# Demo hesabıyla giriş yapıp MCP erişim anahtarını panoya kopyalar.
# Başka hesap için: .\mcp-anahtar.ps1 -Eposta ... -Sifre ...
param(
    [string]$Eposta = 'uye@patitakip.local',
    [string]$Sifre = 'Pati123!',
    [string]$Adres = 'http://localhost:5080'
)
try {
    $govde = @{ email = $Eposta; password = $Sifre } | ConvertTo-Json
    $yanit = Invoke-RestMethod -Method Post -Uri "$Adres/auth/login" -ContentType 'application/json' -Body $govde
    Set-Clipboard -Value $yanit.accessToken
    Write-Host "Anahtar panoya kopyalandi ($Eposta). Yaklasik 1 saat gecerlidir."
} catch {
    Write-Host "Anahtar alinamadi. Once BASLAT.cmd ile uygulamayi calistirin."
    Write-Host $_.Exception.Message
}
