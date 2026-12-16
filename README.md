# HexCompare

Comparador de arquivos byte a byte para Windows. Os arquivos são processados localmente, sem upload e sem conexão com serviços externos.

O programa segue o padrão de janela comum aos softwares Nexotool e Datarestore (`padrao/`, cópia dos repositórios de identidade visual). Há duas versões com as mesmas funções, escolhidas na compilação:

- **Nexotool** (`-p:Marca=nexotool`, padrão): vai para o site Nexotool.
- **Datarestore** (`-p:Marca=datarestore`): fica neste repositório; atualiza pelos releases `vX.Y.Z` daqui.

Só a Nexotool pede licença (conta do site com licença do produto `hexcompare`, liberada por cupom); a Datarestore abre livre. As duas se atualizam sozinhas (faixa abaixo do cabeçalho). O ícone de cada versão fica em `icones/<marca>.ico`.

## Abrir

Dê dois cliques em `Iniciar.cmd` ou abra `app\HexCompare.exe`.

O executável utiliza o **.NET Desktop Runtime 9 para Windows**, já instalado neste computador. Mantenha os arquivos da pasta `app` juntos ao copiar o aplicativo para outro local.

## Instalador e ícone

O script **`HexCompare.iss`** cria o instalador com Inno Setup 6. Ele instala para o usuário atual, adiciona um atalho ao menu Iniciar e oferece um atalho opcional na área de trabalho. Inclui desinstalador e verifica a presença do **.NET Desktop Runtime 9, Windows x64** antes da instalação; o runtime não está embutido.

Se o componente estiver ausente, o instalador informa a versão necessária (**9.0.x, Desktop Runtime, Windows x64**) e oferece abrir a página oficial no navegador. Instale a atualização mais recente da versão 9.0 e execute novamente o instalador do comparador. A instalação do aplicativo só prossegue quando o runtime é detectado. Em instalação silenciosa, a ausência do componente encerra a instalação sem abrir o navegador; use `/LOG` para registrar a orientação.

O ícone de cada marca (`icones/nexotool.ico`, `icones/datarestore.ico`) é usado no executável, na janela, nos atalhos e no instalador.

Para gerar novamente o instalador, a partir da pasta do projeto:

```powershell
dotnet publish HexCompare.csproj -c Release --no-self-contained -p:Marca=nexotool -o app
& 'C:\Program Files (x86)\Inno Setup 6\ISCC.exe' /DMyAppVersion=1.0.1 /DMyAppMarca=nexotool HexCompare.iss
```

Saída: `installer\output\HexCompare-Setup-1.0.1.exe`. Troque `nexotool` por `datarestore` nas duas linhas para a outra marca (apague a pasta `app` antes).

A versão Nexotool vai para o site pelo fluxo **Publicar no site Nexotool** (Actions, só à mão): ele gera o instalador com a versão do `HexCompare.csproj` e cria o release `hexcompare-vX.Y.Z` no win-portal.

## Usar

1. Escolha ou arraste um arquivo para cada cartão. Qualquer extensão é aceita, inclusive arquivos vazios.
2. Clique em **Comparar arquivos**. É possível cancelar a operação.
3. Consulte **Total de diferenças**, destacado acima da lista e atualizado durante a comparação. Cada byte diferente conta como uma diferença, incluindo bytes adicionais no arquivo maior; arquivos idênticos mostram zero. O total abrange os arquivos completos, independentemente da página exibida. Consulte também os SHA-256 dos dois arquivos e use **Copiar** para copiar um hash completo.
4. A lista agrupa bytes consecutivos diferentes em intervalos, por offset absoluto. Cada página contém até 100 intervalos; a prévia mostra até 16 bytes de cada arquivo.
5. Dê dois cliques em um intervalo para inspecionar seus bytes em hexadecimal e ASCII. O explorador navega em grupos de 256 bytes e permite ir a um offset hexadecimal dentro do intervalo. `— ausente —` indica uma posição que só existe no arquivo maior.
6. **Exportar CSV** salva os hashes, os tamanhos, a contagem e todos os intervalos, incluindo a prévia de até 16 bytes por intervalo. O CSV usa ponto e vírgula e UTF-8 com BOM. Escolha um nome novo: arquivos existentes são preservados. Uma exportação cancelada não mantém relatório parcial.

## Limites e funcionamento

- Limite por arquivo: **5 GB decimais (5.000.000.000 bytes)**. Valores maiores são rejeitados antes da leitura completa.
- A comparação é byte a byte no mesmo offset; bytes adicionais no arquivo maior contam como diferenças. Uma inserção pode, portanto, gerar diferenças no restante do arquivo; não é realizado realinhamento de conteúdo.
- SHA-256 é calculado sobre todo o conteúdo bruto de cada arquivo na mesma passagem da comparação. O resultado de igualdade depende da comparação byte a byte.
- Leituras em blocos de 1 MiB, com buffers de tamanho fixo. Não carrega arquivos inteiros na RAM.
- Um mapa temporário de um bit por posição é mantido no diretório temporário do Windows: até **625 MB** por comparação de arquivos de 5 GB. O mapa permite listar todas as diferenças sem armazenar bilhões de objetos na memória.
- O mapa é removido ao trocar arquivos, iniciar outra comparação ou fechar normalmente o aplicativo. Uma interrupção forçada do processo pode deixar um arquivo `hexcompare-*.map` no diretório temporário.
- Os arquivos originais são fechados assim que a comparação termina, inclusive em cancelamentos e falhas. Você pode editá-los, renomeá-los ou excluí-los sem fechar o resultado.
- As prévias e o explorador reabrem o arquivo apenas durante cada leitura e o fecham imediatamente. O tamanho e a data de modificação são conferidos; se houver alteração detectada ou o arquivo estiver inacessível, os bytes aparecem como indisponíveis. Os totais, offsets e hashes da comparação original continuam disponíveis, inclusive no CSV. Faça uma nova comparação para consultar o conteúdo atualizado.
- A navegação percorre o mapa em segundo plano. Uma página com intervalos muito longos pode demorar. A exportação completa pode gerar um CSV grande caso existam muitos intervalos; é possível cancelá-la.

## Desenvolvimento e validação

Requer .NET SDK 9 com suporte a Windows Desktop.

```powershell
dotnet build HexCompare.csproj -c Release -p:Marca=nexotool
dotnet build HexCompare.csproj -c Release -p:Marca=datarestore
dotnet run --project tests/HexCompare.Tests.csproj -c Release
dotnet run --project tests/HexCompare.Tests.csproj -c Release -- --large --ui
dotnet publish HexCompare.csproj -c Release --no-self-contained -o app
```

Os testes verificam diferenças e hashes contra resultados independentes, arquivos vazios, tamanhos distintos, diferenças na fronteira de blocos, paginação, cancelamento, liberação dos originais, alteração e exclusão após comparar, exportação e rejeição acima de 5 GB. A opção `--large` compara dois arquivos esparsos de exatamente 5 GB com uma diferença no último byte. A opção `--ui` realiza uma comparação pela interface e gera sua captura em `tests/bin/Release/net9.0-windows/screenshots`.
