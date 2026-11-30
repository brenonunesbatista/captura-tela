# Prints

Ferramenta de captura de tela para Windows: tira print de qualquer área, janela ou tela, marca, dá nome e salva na pasta certa em poucos segundos. Uso interno, sem rede, sem telemetria.

> Em construção. Fase atual: **A** (esqueleto, bandeja, janela principal, configurações, instância única, CI). O guia completo de uso, os atalhos e o roteiro de teste manual entram na fase F.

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
