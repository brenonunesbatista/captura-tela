# Prints

Ferramenta de captura de tela para Windows: tira print de qualquer área, janela ou tela, marca, dá nome e salva na pasta certa em poucos segundos. Uso interno, sem rede, sem telemetria.

> Em construção. Pronto até agora: fases **A** (bandeja, janela principal, configurações, instância única, CI), **B** (tela inteira e janela ativa, atalhos globais, nomes e pastas, salvar e copiar) **C** (seleção de área em vários monitores, captura com atraso, repetir área) **D** (editor com marcações, borrão e tarja) e **E** (histórico, pastas favoritas, aviso pós-salvar, arrastar e soltar). O guia completo de uso e o roteiro de teste manual entram na fase F.

## Atalhos padrão

| Atalho | Ação |
|---|---|
| Ctrl+Shift+1 | Capturar área (arraste; clique numa janela para pegá-la inteira) |
| Ctrl+Shift+2 | Capturar a janela ativa |
| Ctrl+Shift+3 | Capturar a tela inteira (monitor onde está o mouse) |
| Ctrl+Shift+4 | Repetir a última área |

Troque em Configurações > Atalhos.

Ferramentas do editor (com o foco na imagem): **B** borrar (mosaico), **X** tarja, **S** seta, **C** caixa, **E** elipse, **L** linha, **T** texto, **N** numeração de passos, **H** marca-texto, **R** recortar, **V** selecionar e mover. Ctrl+Z/Ctrl+Y desfazem e refazem; Delete apaga a marcação selecionada; setas movem 1 px (Shift: 10 px); Ctrl+roda, Ctrl+0 e Ctrl+1 controlam o zoom; barra de espaço + arrastar rola a imagem. Shift ao desenhar: linhas a 45° e áreas quadradas.

No editor também: Enter ou Ctrl+S salva, Ctrl+Shift+S salva e copia, Ctrl+C copia a imagem, Alt+1..9 escolhe uma pasta favorita, Esc descarta.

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

O GitHub Actions faz isso sozinho ao criar uma tag `v*` e anexa o `.exe` e um `.zip` portátil ao Release.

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

## Onde ficam os dados do app

`%LOCALAPPDATA%\Prints\` (configurações, histórico, miniaturas e `logs`). Os prints ficam só nas pastas que você escolher.
