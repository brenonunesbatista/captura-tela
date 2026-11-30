# Prints

Ferramenta de captura de tela para Windows: tira print de qualquer área, janela ou tela, marca, dá nome e salva na pasta certa em poucos segundos. Uso interno, sem rede, sem telemetria, sem precisar de administrador.

## Instalar

1. Baixe `Prints.exe` (ou `Prints-portatil.zip`) na página **Releases** do repositório.
2. Coloque o `.exe` numa pasta sua, por exemplo `%LOCALAPPDATA%\Programs\Prints\`. Não precisa instalar nada nem ter o .NET no computador: o executável já leva tudo.
3. Abra o `Prints.exe`. O ícone aparece na bandeja (perto do relógio).

Na primeira vez o Windows SmartScreen pode avisar que o app não é reconhecido (o executável não é assinado). Clique em **Mais informações > Executar assim mesmo**.

Para abrir junto com o Windows: **Configurações > Geral > Iniciar com o Windows**. Ele abre direto na bandeja.

## Usar

1. Aperte um atalho (tabela abaixo) ou clique numa ação na janela principal ou no menu da bandeja.
2. Para **área**: arraste sobre a tela. Clique sem arrastar pega a janela embaixo do mouse. Shift deixa a área quadrada; Esc cancela. A lupa mostra os pixels perto do cursor.
3. O **editor** abre com o print. Marque o que precisar, confira o nome e a pasta na barra de baixo e aperte **Enter** para salvar.
4. Um aviso aparece no canto da tela com o arquivo salvo, com botões para abrir a pasta, copiar ou editar de novo.

### Atalhos globais

| Atalho | Ação |
|---|---|
| Ctrl+Shift+1 | Capturar área (arraste; clique numa janela para pegá-la inteira) |
| Ctrl+Shift+2 | Capturar a janela ativa |
| Ctrl+Shift+3 | Capturar a tela inteira (monitor onde está o mouse) |
| Ctrl+Shift+4 | Repetir a última área |
| (sem atalho) | Capturar com atraso (padrão 3 s; muda em Configurações > Captura) |

Para trocar: **Configurações > Atalhos**, clique no campo e aperte a nova combinação. Apagar o campo desliga o atalho. Se outro programa já usa a combinação, o Prints avisa na hora e na inicialização (balão da bandeja), e o atalho fica sem efeito até você escolher outro.

### Editor

| Tecla | Ferramenta |
|---|---|
| B | Borrar (mosaico). Altera os pixels de verdade: o texto não volta |
| X | Tarja preta |
| S | Seta |
| C | Caixa |
| E | Elipse |
| L | Linha |
| T | Texto |
| N | Numeração de passos (1, 2, 3...) |
| H | Marca-texto |
| R | Recortar |
| V | Selecionar e mover |

- Ctrl+Z / Ctrl+Y desfazem e refazem sem limite. Delete apaga a marcação selecionada; as setas movem 1 px (Shift: 10 px).
- Shift ao desenhar: linhas a 45° e áreas quadradas.
- Ctrl+roda, Ctrl+0 (ajustar) e Ctrl+1 (100%) controlam o zoom; barra de espaço + arrastar rola a imagem.
- Enter ou Ctrl+S salva; Ctrl+Shift+S salva e copia; Ctrl+C copia a imagem; Alt+1..9 escolhe uma pasta favorita; Esc descarta.
- Ao salvar sem nenhum borrão ou tarja aparece o lembrete "Revise se há dados pessoais". Dá para desligar no próprio aviso ou em Configurações > Salvar.

Ordem de desenho no arquivo final: borrões, depois tarjas, depois caixas, setas, números e textos. Assim nada fica "por cima" de um borrão revelando o que estava embaixo.

### Nomes e pastas

O nome segue o padrão de **Configurações > Nomes e pastas** (padrão: `print_{data}_{hora}`). Variáveis:

| Variável | Vira |
|---|---|
| `{data}` | `2026-11-30` |
| `{hora}` | `14-05-09` |
| `{contador}` | `001`, `002`... (número de dígitos configurável; continua de onde parou na pasta) |
| `{rotulo}` | O texto digitado no campo **Nome** do editor |
| `{app}` | O programa capturado (ex.: `chrome`), quando dá para saber |
| `{monitor}` | O número do monitor |

Variável vazia some junto com o separador (`{rotulo}_{data}` sem rótulo vira só a data). Caracteres que o Windows não aceita viram `-`. Se o arquivo já existe, o Prints numera (`nome (2).png`) ou pergunta, conforme a configuração; nunca sobrescreve sem avisar.

Pastas favoritas (até 9) ficam em **Configurações > Pastas favoritas** e aparecem no editor com Alt+1..9. As últimas pastas usadas aparecem no menu de pastas. Também dá para criar uma subpasta por data.

Se não der para salvar (pasta sem permissão, disco cheio, pasta de rede fora do ar, caminho longo demais), o editor continua aberto com a imagem e mostra o motivo em português. Escolha outra pasta e tente de novo.

### Histórico

**Histórico** na janela principal ou na bandeja: miniaturas dos últimos 300 prints, com busca por nome, filtro por pasta, abrir, abrir a pasta, copiar, editar de novo, renomear (F2) e mandar para a Lixeira (Del). Arraste uma miniatura para o Teams, e-mail ou Explorer para anexar o arquivo. O histórico guarda só o caminho e uma miniatura da imagem final (já com borrões); nunca o original.

## Onde ficam os dados do app

Tudo em `%LOCALAPPDATA%\Prints\`:

| Arquivo/pasta | O que é |
|---|---|
| `settings.json` | Todas as configurações (pode ser apagado para voltar ao padrão) |
| `historico.json` e `miniaturas\` | Histórico |
| `copiados\` | Prints só copiados, se a opção de guardá-los no histórico estiver ligada |
| `logs\` | Log de erros e do tempo de abertura, sem conteúdo dos prints |

Os prints ficam só nas pastas que você escolher (padrão: `Imagens\Prints`).

## Desinstalar

1. Clique com o botão direito no ícone da bandeja > **Sair**.
2. Se ligou "Iniciar com o Windows", desligue antes em Configurações (ou apague o valor `Prints` em `HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Run`).
3. Apague o `Prints.exe` e a pasta `%LOCALAPPDATA%\Prints\`.

Os prints salvos não são apagados.

## Roteiro de teste manual (Windows)

O CI compila e roda os testes automáticos (nomes, pastas, salvar, histórico, configurações, atalhos, mosaico, tarja, desfazer). Tudo que envolve tela, mouse, teclado e área de transferência só dá para conferir no Windows. Marque cada item:

**Inicialização e bandeja**
- [ ] Abrir o `.exe`: ícone na bandeja e janela principal aparecem em menos de 1 s.
- [ ] Abrir de novo com ele já aberto: não cria um segundo; a janela existente aparece.
- [ ] Fechar a janela (X): continua na bandeja. Menu da bandeja > Sair encerra de vez.
- [ ] Ligar "Iniciar com o Windows", reiniciar: abre só na bandeja.
- [ ] Trocar o Windows entre claro e escuro: o app acompanha. Ligar o alto contraste: o app usa as cores do sistema.

**Captura**
- [ ] Ctrl+Shift+1 com 2 monitores (se possível com escalas diferentes, ex.: 100% e 150%): a área selecionada sai do tamanho exato, sem borda nem deslocamento, inclusive cruzando os dois monitores.
- [ ] Clique sem arrastar sobre uma janela: pega a janela inteira.
- [ ] Esc durante a seleção cancela sem deixar nada na tela.
- [ ] Ctrl+Shift+2 numa janela maximizada e numa normal.
- [ ] Ctrl+Shift+3: pega o monitor onde está o mouse.
- [ ] Captura com atraso: abrir um menu durante a contagem; o menu sai no print.
- [ ] Ctrl+Shift+4 repete a mesma área. Desconectar um monitor e repetir: avisa em vez de capturar errado.
- [ ] Janela do Prints aberta durante a captura: não aparece no print.
- [ ] Vídeo ou jogo em tela cheia: se sair preto, o app avisa.

**Editor e privacidade**
- [ ] Borrar um texto, salvar, abrir o arquivo com zoom: o texto é ilegível.
- [ ] Tarja preta sobre um dado: no arquivo é preto sólido.
- [ ] Seta, caixa, texto e número por cima de um borrão: aparecem por cima, e o borrão continua.
- [ ] Recortar e salvar: o arquivo tem só a parte recortada.
- [ ] Ctrl+Z várias vezes e Ctrl+Y de volta.
- [ ] Salvar sem borrão: aparece o lembrete de dados pessoais; "não mostrar de novo" funciona.
- [ ] Colar (Ctrl+V) a imagem copiada no Word, Paint, Teams e Outlook.

**Salvar**
- [ ] Nome com `/ : * ? " < > |`: salva trocando por `-`.
- [ ] Salvar duas vezes com o mesmo nome: cria `nome (2)` ou pergunta, conforme a configuração.
- [ ] Pasta sem permissão (ex.: `C:\Windows`): mensagem clara e editor continua aberto com a imagem.
- [ ] Pasta de rede desconectada: mensagem clara, sem travar.
- [ ] Caminho muito longo: encurta o nome ou explica.
- [ ] Alt+1..9 escolhe as favoritas; subpasta por data é criada.
- [ ] Aviso pós-salvar: "Abrir pasta" seleciona o arquivo no Explorer.

**Histórico**
- [ ] Os prints salvos aparecem com miniatura; busca e filtro funcionam.
- [ ] Renomear (F2) e excluir (vai para a Lixeira).
- [ ] Arrastar uma miniatura para o Teams ou para uma pasta.
- [ ] Apagar um arquivo pelo Explorer: o histórico mostra "arquivo não encontrado".

**Atalhos**
- [ ] Trocar um atalho e usar o novo sem reiniciar.
- [ ] Escolher um atalho usado por outro programa: aviso de conflito.

**Desempenho** (anote os números)
- [ ] Tempo de abertura e memória em repouso: aparecem em `%LOCALAPPDATA%\Prints\logs\` ("Pronto em ... ms" e "Memória após 20 s"). Meta: abrir em até 1 s e ficar abaixo de ~80 MB parado na bandeja.
- [ ] Do atalho até a tela congelada aparecer: sem atraso perceptível.
- [ ] Abrir e fechar o editor 10 vezes com prints de tela inteira: a memória volta perto do valor em repouso (Gerenciador de Tarefas).

## Criar um novo módulo

A captura de imagem é um módulo. Uma funcionalidade nova (por exemplo, gravação de tela) entra como outro módulo, sem mexer na captura:

1. Crie um projeto `src/Prints.NomeDoModulo` (`net10.0-windows`, `UseWPF`) que referencia `Prints.Core`.
2. Crie uma classe que implementa `IModulo` (`src/Prints.Core/Modulos/IModulo.cs`):
   - `Id` estável (ex.: `"gravacao"`), `Nome`, `Ordem`;
   - `RegistrarServicos`: registre seus serviços no contêiner;
   - `Inicializar`: pegue os serviços compartilhados de que precisa (`ISettingsService`, `ISaveService`, `IHistoryService`, `INotificacaoService`, `ILog`...);
   - `Acoes`: uma `AcaoModulo` por comando, com `Id` (ex.: `"gravacao.iniciar"`), texto, descrição, glifo (Segoe Fluent Icons), atalho padrão opcional e `Executar`.
   - Opcional: `CriarPaginaConfiguracoes()` devolve uma aba própria em Configurações.
3. Referencie o projeto em `src/Prints.App/Prints.App.csproj` e acrescente `new SeuModulo()` em `CriarModulos()` (`src/Prints.App/App.xaml.cs`).
4. Pronto: as ações aparecem sozinhas na janela principal, no menu da bandeja e em Configurações > Atalhos, com detecção de conflito de atalho.

Regras: um módulo não referencia outro módulo; o que for compartilhado vai para `Prints.Core` (interface) e `Prints.Armazenamento` (implementação). Registre a decisão em `DECISIONS.md`.

## Compilar

Requer o SDK do .NET 10.

```
dotnet build Prints.sln
dotnet test Prints.sln
```

No Linux também compila (`EnableWindowsTargeting`), mas só os testes rodam; o app precisa do Windows.

Gerar o .exe:

```
dotnet publish src/Prints.App -c Release -r win-x64 --self-contained -p:PublishSingleFile=true -o publicar
```

O GitHub Actions faz isso sozinho ao criar uma tag `v*` (ex.: `v0.1.0`) e anexa o `.exe` e um `.zip` portátil ao Release.

## Estrutura

| Projeto | O que tem |
|---|---|
| `src/Prints.Core` | Interfaces, modelos e lógica sem interface (testável em qualquer SO) |
| `src/Prints.Armazenamento` | Configurações, histórico, pastas, nomes de arquivo e log |
| `src/Prints.Captura` | Módulo de captura |
| `src/Prints.Editor` | Editor de imagem |
| `src/Prints.App` | O executável: bandeja, janelas, inicialização |
| `tests/Prints.Testes` | Testes (xUnit) |

Decisões de arquitetura: [DECISIONS.md](DECISIONS.md).
