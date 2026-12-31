---
name: windows-visual-mac
description: Instala, ajusta, conserta, desfaz ou modifica o projeto windows-visual-mac, que deixa o Windows 11 com cara de macOS (barra, dock, widgets, central, agenda, fundo animado, cursor, sons, Bolinhas e SomTeclas). Use quando a pessoa citar o projeto, uma dessas partes ou quiser mudar o programa em programas/Mac.
---

# windows-visual-mac

Repositório: https://github.com/gabrieliannini-cell/windows-visual-mac

Este arquivo diz como trabalhar no projeto. Os fatos ficam nos documentos dele: leia o que a tarefa pede antes de responder e não complete de memória. Sem acesso aos arquivos, peça que a pessoa cole o documento.

| Tarefa | Leia |
|---|---|
| Visão geral, pastas e requisitos | `llms.txt` |
| Riscos, partes manuais, desfazer | `README.pt-BR.md` |
| Instalar, usar, configurar, atualizar da 2.0.0 | `docs/mac.md` |
| Botões das janelas e efeito gênio | `docs/bolinhas.md` |
| Fundo animado | `docs/fundo.md` |
| Agenda do Google | `docs/agenda-google.md` |
| Widget de limites do Claude | `docs/limites-claude.md` |
| Widget de CPU, GPU, memória e temperatura | `docs/consumo.md` |
| Notebook quente, frequência, ventoinha, tampa e hibernação | `docs/calor.md` |
| Gestos do touchpad | `docs/gestos.md` |
| Tema do Chrome | `docs/chrome.md` |
| Remover Xbox e Epic, telemetria, Windows Update | `docs/limpeza.md` |
| Algo deu errado | `docs/problemas-comuns.md` |

## Regras de segurança

1. Antes de cada script, diga o que ele altera (registro, barra de tarefas, sons, cursor) e como desfazer. Espere a pessoa confirmar.
2. Peça confirmação à parte para o que exige administrador: `ajustes/unificar.ps1`, `ajustes/limpeza.ps1`, `ajustes/tampa.ps1` e a ventoinha de ThinkPad, que instala um driver e é experimental. No `limpeza.ps1`, rode antes com `-Simular` e nunca inclua uma parte que a pessoa não pediu.
3. Sugira um ponto de restauração antes da primeira alteração.
4. Avise antes de instalar o Bolinhas: Win+D passa a fechar a janela da frente. Sem `--menu-iniciar` (o `INSTALAR.cmd` usa), a tecla Windows sozinha para de abrir o Iniciar.
5. Nunca mostre nem publique o endereço iCal de `~\Agenda\endereco.txt`.
6. O projeto foi testado em um único computador. Não prometa que funciona em outro.

## Instalar

Para a maioria, basta o `INSTALAR.cmd` (`-Simular` antes, para ver o que ele faria). O Visual Mac e o Seelen UI não rodam juntos.

1. Pergunte a versão do Windows, quantos monitores há, a escala de cada um e quais partes a pessoa quer. Todas são opcionais.
2. Confira os requisitos só das partes escolhidas.
3. Siga o `docs/mac.md`; para as partes manuais, o README.pt-BR.md, um passo por vez.
4. No fim, liste o que foi instalado e o comando para desfazer cada parte.

## Mexer em programas/Mac

WPF só por código, C# 5 (o `csc.exe` do .NET Framework 4.0 não aceita versões novas). Um arquivo por parte: `Mac.cs` (início e janelas do Windows), `Barra.cs`, `Dock.cs`, `Widgets.cs`, `Central.cs`, `Agenda.cs`, `Fundo.cs`.

```powershell
programas\Mac\compilar.cmd
programas\Mac\Mac.exe --teste | Out-Host
programas\Mac\Mac.exe --prova PASTA | Out-Host
```

- `--teste` roda os testes de lógica sem janelas; o código de saída é o número de falhas. Ele também lê, sem alterar, som, rede e bateria.
- `--prova PASTA` desenha dock, barra, widgets, central e agenda em PNG, sem mostrar nada na tela. Confira as imagens.
- `--fundo-teste VIDEO` toca o vídeo numa janela comum por 8 s.
- Há uma só instância: feche a instalada (`--sair`) antes de abrir a compilada.
- Para instalar a mudança, rode o `INSTALAR.cmd`.
- Erros vão para `%LOCALAPPDATA%\VisualMac\mac.log`.
- Widget não lê o sistema de fora: um script em `programas/Dados` grava um JSON em `%LOCALAPPDATA%\VisualMac\dados` (em `.tmp`, trocado com `os.replace`) e o `Widgets.cs` o lê. Dado ausente ou velho aparece como traço ou aviso, nunca como número antigo.

## Estilo do projeto

- Textos, nomes de arquivos, comentários e commits em português do Brasil. `llms.txt` e `README.md` ficam em inglês.
- Frases curtas e diretas. Diga o que não foi testado.
- Python com a biblioteca padrão sempre que der. Programas que ficam abertos aceitam `--sair` e `--teste` e têm uma só instância.
- Todo script que altera o sistema precisa de um jeito de desfazer, documentado no README.pt-BR.md.
- Não inclua vídeos, cursores nem ícones de terceiros. Fonte, só com licença que permita e com o texto dela junto.
- Não inclua dados pessoais nem caminhos com nome de usuário.
- Registre a mudança no `CHANGELOG.md`, em "Não lançado". Se mudar pastas, requisitos ou comandos, atualize também `README.pt-BR.md`, `llms.txt` e este arquivo.
