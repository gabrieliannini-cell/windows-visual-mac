# Widget "Limites do Claude"

![Widget](imagens/limites.png)

Mostra quanto já foi usado da sessão de 5 horas e da semana, e quando cada limite renova. A barra fica laranja a partir de 75% e vermelha a partir de 90%. Pode ser arrastado, como o calendário.

## Requisitos

- Claude Code instalado e conectado a um plano com limites (testado no Pro).
- A barra do [Visual Mac](mac.md) e Python 3 de python.org (o da Microsoft Store não serve).

## Instalação

Rode o `INSTALAR.cmd`. Se existir `~/.claude.json`, ele oferece o widget, copia `programas/Dados/limites.py` para `%LOCALAPPDATA%\VisualMac\Limites`, cria um atalho na pasta Inicializar e abre o script.

## Como funciona

`limites.py` roda `claude -p "/usage"` a cada 90 segundos. Nos testes, o comando custou 0 e não gastou o limite. Se algum dia ele indicar custo, o programa para sozinho. Depois, lê só os percentuais e horários do cache local do Claude Code (`~/.claude.json`) e grava `%LOCALAPPDATA%\VisualMac\dados\limites.json`. Não lê senha nem token. O registro fica em `limites.log`, ao lado do script.

Esse cache é interno do Claude Code e pode mudar em uma atualização. Se os dados passarem de 15 minutos sem mudar, o widget avisa "Desatualizado".

No Git Bash, `/usage` vira um caminho de pasta e o comando passa a gastar uso. Teste pelo PowerShell.

## Como desfazer

`INSTALAR.cmd -Desfazer` remove tudo o que foi instalado. Para tirar só este widget: rode `python "$env:LOCALAPPDATA\VisualMac\Limites\limites.py" --sair`, apague o atalho `Visual Mac - Limites` e o arquivo `dados\limites.json`.
