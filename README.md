# River Tech PDV Windows — Atualizador remoto 0.1.1

Este pacote parte do aplicativo Windows existente e adiciona atualização remota independente do ERP.

## O que foi preservado
- Aplicativo Windows .NET 8 + WebView2.
- Origem local segura `https://pdv.rivertech.local/PDV/index.html`.
- Perfil persistente em `%LOCALAPPDATA%\RiverTech\PDV\WebView2`.
- Janelas auxiliares e encaminhamento de links externos.
- Conteúdo web do PDV incluído localmente nas pastas `PDV` e `assets`.

## Atualizador
- Verifica automaticamente a última versão estável do GitHub Releases.
- Botão nativo **Atualizar sistema** para verificar manualmente.
- Baixa apenas instaladores HTTPS publicados no repositório oficial configurado.
- Exige arquivo SHA-256 correspondente e valida o hash antes de executar.
- Permite atualizar agora ou agendar instalação.
- O atualizador aguarda o processo `RiverTech.PDV` encerrar antes de iniciar o Inno Setup.
- Tarefa agendada também tenta novamente no próximo logon se o computador estiver desligado no horário.

## Repositório independente
O código está configurado para consultar: `HericlysCyber/river-tech-pdv-windows`.
Crie esse repositório no GitHub como **público** (os instaladores e arquivos de release também ficarão públicos) ou ajuste o identificador em `UpdateManager.cs` se escolher outro nome.

## Requisitos para compilar
- Windows 10/11 x64.
- .NET 8 SDK.
- Inno Setup 6.
- Microsoft Edge WebView2 Runtime nos computadores clientes.

## Compilar
Abra PowerShell nesta pasta e execute:

```powershell
powershell -ExecutionPolicy Bypass -File ".\publicar-windows.ps1"
```

Depois abra `RiverTech-PDV.iss` no Inno Setup e compile com Ctrl+F9. O instalador será criado em `installer`.

## Publicar uma versão futura
Para cada nova versão, altere a versão no `.csproj` e em `RiverTech-PDV.iss`, gere o instalador e crie um GitHub Release com tag, por exemplo `v0.1.2`. Anexe exatamente `Instalador_River_Tech_PDV_0.1.2.exe` e o arquivo `Instalador_River_Tech_PDV_0.1.2.exe.sha256` contendo o SHA-256 do instalador.

Exemplo para gerar o hash no PowerShell:

```powershell
(Get-FileHash ".\installer\Instalador_River_Tech_PDV_0.1.2.exe" -Algorithm SHA256).Hash | Out-File ".\installer\Instalador_River_Tech_PDV_0.1.2.exe.sha256" -Encoding ascii
```

## Atenção
- As máquinas com o PDV 0.1.0 precisam receber uma instalação manual única do 0.1.1. A partir do 0.1.1, as versões futuras poderão ser instaladas remotamente.
- O pacote foi preparado e validado estaticamente, mas ainda precisa ser compilado e testado em Windows. Não considerar o atualizador validado até testar download, hash, atualização imediata e agendamento.
- O hash SHA-256 detecta corrupção/troca do arquivo em trânsito, mas não substitui assinatura digital Authenticode do publicador.
