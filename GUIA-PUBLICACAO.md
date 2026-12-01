# Guia de publicação do River Tech PDV

1. Crie no GitHub o repositório `river-tech-pdv-windows`, separado do ERP.
2. Envie o conteúdo desta pasta para a raiz do repositório.
3. No Windows, execute `publicar-windows.ps1`.
4. Compile `RiverTech-PDV.iss` no Inno Setup.
5. Instale a versão 0.1.1 em um computador de teste e valide login, venda, impressão e janelas auxiliares.
6. Para testar a atualização remota, publique uma versão posterior (por exemplo 0.1.2) como Release e anexe o instalador e seu `.sha256`.

O repositório e os assets de Release precisam ser públicos para o mecanismo atual, que consulta a API pública do GitHub sem token.
