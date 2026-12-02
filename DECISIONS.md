# Decisões

Registro curto das decisões relevantes. Só acrescentar; para mudar uma decisão, escreva uma nova entrada que substitui a anterior.

## 2026-11-30 — .NET 10 LTS em vez de .NET 8
O .NET 8 saiu de suporte em 10/11/2026. O .NET 10 é LTS com suporte até novembro de 2028. Aprovado pelo Breno.

## 2026-11-30 — WPF, não WinUI 3
App de bandeja, simples, publicado como um único .exe sem MSIX. WPF faz isso sem empacotamento e compila no Linux com `EnableWindowsTargeting`. WinUI 3 não traz ganho que compense.

## 2026-11-30 — Estrutura em módulos
Projetos: `Prints.Core` e `Prints.Armazenamento` (net10.0, sem interface, testáveis em qualquer SO), `Prints.Captura` e `Prints.Editor` (WPF), `Prints.App` (exe) e `Prints.Testes` (xUnit). Cada funcionalidade é um `IModulo` registrado em `App.CriarModulos()`; a janela principal e a bandeja são montadas a partir das ações dos módulos. A gravação de tela futura será `Prints.Gravacao`, sem depender de `Prints.Captura`.

## 2026-11-30 — Dependências
Só pacotes da Microsoft com licença MIT (`Microsoft.Extensions.DependencyInjection`) e xUnit (Apache 2.0) nos testes. Bandeja com o `NotifyIcon` do WinForms (parte do .NET, MIT). Sem SkiaSharp: mosaico e tarja serão C# puro sobre o buffer de pixels.

## 2026-11-30 — Configurações em JSON
`%LOCALAPPDATA%\Prints\settings.json`, gravado de forma atômica (arquivo temporário + troca). Arquivo corrompido é renomeado para `settings.json.corrompido-<data>` e o app abre com os padrões. Enums gravados como texto. O único uso do registro é a opção "Iniciar com o Windows" (chave `Run` do usuário atual).

## 2026-11-30 — Atalhos padrão
Ctrl+Shift+1 (área), Ctrl+Shift+2 (janela ativa), Ctrl+Shift+3 (tela inteira), Ctrl+Shift+4 (repetir última área). Evitamos Ctrl+Alt porque no teclado ABNT2 ele equivale ao AltGr (Ctrl+Alt+Q digita "/"), e PrintScreen porque o Windows 11 o usa para a Ferramenta de Captura e muitos notebooks exigem Fn. PrintScreen pode ser escolhido nas configurações.

## 2026-11-30 — Captura por GDI BitBlt
Para imagem estática, BitBlt da tela virtual com DPI Per-Monitor V2 é instantâneo, não mostra borda amarela e funciona com coordenadas negativas. Windows.Graphics.Capture fica para o módulo de gravação. Janelas protegidas (DRM) saem pretas: detectar e avisar.

## 2026-11-30 — Publicação sem compressão
`dotnet publish` self-contained, arquivo único, ReadyToRun, sem compressão (≈175 MB). Compressão reduziria para algo perto da metade, mas descompacta a cada abertura e deixa a inicialização mais lenta. Revisar na fase F com medições.

## 2026-11-30 — Campo Nome e {rotulo}
Se o padrão de nome tem `{rotulo}`, o campo Nome do editor começa vazio e o que for digitado vira o rótulo (o resto do padrão continua). Sem `{rotulo}` no padrão, o campo já vem com o nome automático selecionado e o que for digitado substitui o nome inteiro. Embaixo do campo aparece o caminho final. (Interpretação a confirmar com o Breno.)

## 2026-11-30 — Ctrl+C no editor
Ctrl+C sempre copia a imagem, mesmo com o foco no campo Nome, porque é o fluxo principal. A área de transferência recebe PNG (navegadores, WhatsApp Web, chats) e bitmap (Office, Paint, e-mail).

## 2026-11-30 — Notificação provisória
Até a fase E, o aviso depois de salvar é o balão da bandeja (vira notificação do Windows e não rouba o foco). Na fase E entra o aviso próprio com Abrir pasta, Copiar e Renomear.

## 2026-11-30 — Overlay de seleção
Uma janela sem borda por monitor, posicionada com `SetWindowPos` em pixels físicos, mostrando a fatia da tela congelada em 1:1. O estado da seleção fica em pixels físicos globais (lidos com `GetCursorPos`), então a área atravessa monitores com escalas diferentes. Soltar o botão já confirma (meta de 3 interações: atalho, selecionar, Enter no editor); para ajuste fino, as setas movem o cursor 1 px antes ou durante o arrasto. Shift faz a seleção quadrada. Clique sem arrastar (ou Enter/Espaço) pega a janela inteira sob o mouse. Esc ou clique direito cancela. O recorte sai da imagem congelada, então nada do overlay entra no print.

## 2026-11-30 — Captura com atraso
Contagem regressiva num quadradinho no canto que não pega o foco (menus e dicas continuam abertos) e some antes da captura; depois a tela é congelada e o overlay abre normalmente. "Repetir a última área" captura direto, sem overlay, e a área fica em `settings.json`.

## 2026-11-30 — Editor e exportação
Marcações são registros imutáveis em `Prints.Core` (desfazer/refazer por instantâneos, ilimitado). A exportação tem duas etapas: o Core aplica mosaico e depois tarja direto nos pixels de uma cópia da original e recorta; o WPF desenha as marcações vetoriais por cima, na ordem destaque → caixa/elipse/linha → seta → passos → texto. A tela do editor usa o mesmo caminho, então o que se vê é o que sai. A imagem original sem borrão só existe em memória enquanto o editor está aberto. Mosaico: bloco = máx(6 px, lado menor ÷ 5), média dos pixels originais, sobra menor que meio bloco juntada ao vizinho (nenhuma faixa fina escapa). O aviso "Revise se há dados pessoais" aparece uma vez por print, ao salvar ou copiar sem borrão/tarja, e pode ser desligado na própria caixa ou em Configurações.

## 2026-11-30 — Cores e ícones da barra
Paleta favorita (vermelho, amarelo, verde, azul, preto, branco, laranja) e até 6 cores recentes escolhidas em "…" (seletor de cores do Windows), gravadas em `settings.json`. Os ícones da barra são símbolos Unicode (Segoe UI Symbol), que existem no Windows 10 e 11 sem depender da fonte de ícones.

## 2026-11-30 — Histórico e aviso pós-salvar (substitui a "Notificação provisória")
O histórico é um índice em `historico.json` (até 300 itens) com miniaturas PNG próprias; os arquivos ficam nas pastas do usuário e nunca são apagados por "Limpar histórico". Prints só copiados entram no histórico apenas se a opção estiver ligada, e o app guarda a imagem FINAL (já com borrões) em `%LOCALAPPDATA%\Prints\copiados`. Excluir manda para a Lixeira (`Microsoft.VisualBasic.FileIO`, parte do .NET). O aviso depois de salvar é uma janelinha própria no canto (não pega o foco, some em 7 s, fica enquanto o mouse estiver em cima) com Abrir pasta, Copiar e Renomear; o balão da bandeja ficou só para avisos de atalho em conflito. Arrastar do histórico entrega o arquivo real (FileDrop).

## 2026-11-30 — {rotulo} confirmado
O Breno confirmou a interpretação do campo Nome com `{rotulo}` registrada acima; ela deixa de ser provisória.

## 2026-11-30 — Acabamento (fase F)
- Alto contraste do Windows: o app troca o tema próprio pelas cores do sistema e volta sozinho quando o alto contraste é desligado.
- Medições: o log registra o tempo de abertura ("Pronto em ... ms") e a memória 20 s depois, só números do processo. O editor força uma coleta de memória ao fechar, porque a imagem original de tela inteira pode ter dezenas de MB.
- README completo com instalação, uso, dados do app, desinstalação, roteiro de teste manual e como criar um módulo.
