# Limpeza do Windows (opcional)

`ajustes/limpeza.ps1` remove o Xbox e a Epic, reduz o envio de dados à Microsoft e limita o Windows Update. Nada disso é necessário para o visual de macOS. Cada parte é escolhida à parte.

## Uso

Primeiro veja o que mudaria, sem alterar nada:

```
powershell -ExecutionPolicy Bypass -File ajustes\limpeza.ps1 -Simular -Xbox -Telemetria -Atualizacoes -Epic
```

Depois, em um PowerShell **como administrador**, rode sem `-Simular` e só com as partes que quiser. O script tenta criar um ponto de restauração antes. Reinicie no fim.

| Opção | O que faz | Cuidado |
|---|---|---|
| `-Xbox` | Remove os aplicativos do Xbox e a Game Bar do seu usuário e desativa os serviços | Jogos da Microsoft Store param. Controle de Xbox sem fio pode parar, inclusive na Steam |
| `-Telemetria` | Desliga serviços, tarefas e políticas de coleta, relatórios de erro, sugestões da web na busca e a fala online | A digitação por voz (Win+H) pode parar. O Edge e o Windows podem mostrar "gerenciado pela organização" |
| `-Atualizacoes` | Pede ao Windows Update para não trazer drivers, prévias opcionais nem versões novas | Reveja antes de a sua versão do Windows perder o suporte |
| `-Epic` | Desinstala o Epic Games Launcher; mostra os jogos registrados e pede para digitar SIM | O desinstalador da Epic também apaga os jogos dela |

A Steam não é alterada.

## O que não dá para garantir

- O Windows Home sempre envia um mínimo de dados. Atualizações, Loja, OneDrive e conta Microsoft continuam se comunicando.
- O envio de amostras do antivírus não é alterado, porque isso reduz a proteção.
- As correções de segurança vêm no mesmo pacote mensal das outras. O Windows Home pode ignorar o bloqueio de versão.
- `XboxGameCallableUI` não pode ser removido. O Xbox pode voltar em contas novas do Windows.
- As opções que ficam no usuário valem para a conta que rodou o script como administrador.

## Como desfazer

```
powershell -ExecutionPolicy Bypass -File ajustes\limpeza.ps1 -Desfazer
```

Devolve registro, serviços e tarefas ao que eram antes da primeira vez, guardados em `%ProgramData%\windows-visual-mac\limpeza.json`. Os aplicativos removidos precisam ser instalados de novo.

## O que foi testado

Uma versão anterior, com as mesmas mudanças, foi aplicada em um computador com Windows 11 Home. Deste script foram testados o `-Simular` e o `-Teste`, que confere o guardar e o desfazer em uma chave temporária. Ele ainda não foi rodado por completo como administrador.
