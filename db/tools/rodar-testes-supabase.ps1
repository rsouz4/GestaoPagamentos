# Roda os testes dos serviços contra o Supabase de verdade, com a conta de teste.
#
# ATENÇÃO: cada teste APAGA todos os dados da conta de teste. Por isso o e-mail abaixo
# precisa começar com "teste@" (os testes recusam qualquer outro). Nunca use a conta de uso real.
#
# A senha é pedida na hora, sem aparecer na tela, fica só na memória deste processo e as variáveis
# são removidas ao final. Nada é gravado em arquivo.
#
# Uso, na raiz do repositório:  .\db\tools\rodar-testes-supabase.ps1
$ErrorActionPreference = 'Stop'

$email = 'teste@teste.com'
$segura = Read-Host "Senha da conta de teste ($email)" -AsSecureString
if ($segura.Length -eq 0) { throw 'Senha vazia: nada foi executado.' }

$ponteiro = [Runtime.InteropServices.Marshal]::SecureStringToBSTR($segura)
try { $env:SUPABASE_TESTE_SENHA = [Runtime.InteropServices.Marshal]::PtrToStringBSTR($ponteiro) }
finally { [Runtime.InteropServices.Marshal]::ZeroFreeBSTR($ponteiro) }

$env:SUPABASE_TESTE_EMAIL = $email
$env:GESTAO_TESTES_ARMAZENAMENTO = 'Supabase'

try {
    Set-Location (Join-Path $PSScriptRoot '..\..')
    Write-Host 'Rodando contra o Supabase. Leva uns 10 minutos (cada teste faz várias chamadas pela internet)...'
    dotnet test GestaoPagamentos.Tests
}
finally {
    Remove-Item Env:GESTAO_TESTES_ARMAZENAMENTO, Env:SUPABASE_TESTE_EMAIL, Env:SUPABASE_TESTE_SENHA -ErrorAction SilentlyContinue
    Write-Host 'Variáveis de ambiente removidas.'
}
