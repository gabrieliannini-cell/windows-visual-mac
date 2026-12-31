# Agenda do Google

## O que aparece

O calendário do [Visual Mac](mac.md) mostra os próximos eventos e marca os dias com bolinhas. Clicando nele, abre a agenda com as visões **Dia**, **Semana** e **Mês**, uma caixa para mostrar ou ocultar cada agenda e o botão "Abrir no Google Agenda".

![Agenda](imagens/agenda.png)

Os dois leem `%LOCALAPPDATA%\VisualMac\dados\eventos.json`, gravado por `programas/Dados/sincronizar.py`.

## Instalação

1. Salve o endereço iCal em `%USERPROFILE%\Agenda\endereco.txt` (passos abaixo).
2. Rode o `INSTALAR.cmd`, com Python 3 de python.org instalado (o da Microsoft Store não serve), e aceite os eventos do Google Agenda. Ele baixa pelo pip o pacote `tzdata`, de fusos horários.

Os eventos são sincronizados na instalação e a cada login.

## Como obter o endereço iCal

1. No Google Agenda, abra as configurações da agenda desejada.
2. Procure a seção de integração da agenda e a opção **"Endereço secreto no formato iCal"**.
3. Copie o link.

Observação: os nomes desses menus não estão no repositório. Confira na interface atual do Google.

## Onde o script espera o endereço

- Arquivo padrão: `~/Agenda/endereco.txt` (no Windows, `%USERPROFILE%\Agenda\endereco.txt`).
- Outro arquivo: `python sincronizar.py --endereco CAMINHO`.
- Formato: uma agenda por linha, como `Nome | #cor | URL` ou só a URL.
- Linhas vazias e linhas que começam com `#` são ignoradas.
- Cor inválida ou ausente: o script usa uma cor da lista interna.
- Só aceita `https` em `calendar.google.com`. Outros endereços são recusados.

## Como rodar e o que aparece na saída

Para sincronizar sem esperar o próximo login:

`python "$env:LOCALAPPDATA\VisualMac\Agenda\sincronizar.py"`

- Opções: `[--endereco CAMINHO] [--saida CAMINHO]`.
- `--saida` padrão: `%LOCALAPPDATA%\VisualMac\dados\eventos.json`.
- Sucesso: `N eventos de M agenda(s) gravados em CAMINHO`.
- Sem endereço: `Sem endereço em ... - mantendo o eventos.json anterior.` (código 0).
- Falha numa agenda: `Agenda 'Nome': falha (TipoDeErro). Nada foi gravado.`
- Erro no arquivo de endereços: `Erro no arquivo de endereços: ...`

O script só lê as agendas e grava o JSON. A janela vai de 2 meses antes a cerca de 12 meses depois de hoje.

## Segurança do endereço

O endereço secreto dá acesso à agenda inteira, não só aos eventos que aparecem na tela. Por isso:

- ele nunca vai para o git; o padrão `~/Agenda` fica fora do repositório;
- não deve ir para print, conversa ou issue;
- o script não imprime nem grava a URL, e as mensagens de erro também não a mostram.

## Se o endereço vazar

1. Confira na tela de integração da agenda se existe opção de redefinir o endereço. Não consegui confirmar isso.
2. Troque o endereço em `endereco.txt` pelo novo, ou remova o antigo se não houver como trocá-lo.
3. Rode o script de novo para atualizar o `eventos.json`.
4. Trate o endereço antigo como público: quem o tiver continua lendo a agenda.

## Limitações

- Os horários são convertidos para o fuso de São Paulo.
- Regra com ordinal em `BYDAY`, como `2MO`, vira só o dia da semana (`MO`). O número é ignorado, então vira "toda segunda".
- Sem login novo (ou sem rodar o script), os eventos não mudam.

## Como desfazer

`INSTALAR.cmd -Desfazer` remove o script e o atalho. O `eventos.json` fica em `dados\`; apague se quiser.

## Teste

Na pasta do projeto, rode `python programas\Dados\test_sincronizar.py`. A saída esperada é `test_sincronizar: OK`. Os dados do teste são inventados.
