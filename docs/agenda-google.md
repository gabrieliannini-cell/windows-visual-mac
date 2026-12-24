# Agenda do Google no painel

## O que o widget mostra

O widget da Seelen UI (`seelen/widgets/agenda/src/index.js`) exibe eventos de uma ou mais agendas do Google Agenda, em três visões: **Dia**, **Semana** e **Mês**. Na lateral, cada agenda tem uma caixa para mostrar ou ocultar, e há o botão "Abrir no Google Agenda". Clicar num evento abre um balão com título, horário, local e nome da agenda.

O widget lê `eventos.json` pelo `read_data_file`. Sem esse arquivo, usa o conteúdo embutido, que vem vazio.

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

`python sincronizar.py [--endereco CAMINHO] [--saida CAMINHO]`

- `--saida` padrão: `eventos.json` na pasta atual.
- Sucesso: `N eventos de M agenda(s) gravados em CAMINHO`.
- Sem endereço: `Sem endereço em ... - mantendo o eventos.json anterior.` (código 0).
- Falha numa agenda: `Agenda 'Nome': falha (TipoDeErro). Nada foi gravado.`
- Erro no arquivo de endereços: `Erro no arquivo de endereços: ...`

O script só lê as agendas e grava o JSON. A janela vai de 2 meses antes a cerca de 12 meses depois de hoje.

## Segurança do endereço

O endereço secreto dá acesso à agenda inteira, não só aos eventos que o widget mostra. Por isso:

- ele nunca vai para o git; o padrão `~/Agenda` fica fora do repositório;
- não deve ir para print, conversa ou issue;
- o script não imprime nem grava a URL, e as mensagens de erro também não a mostram.

## Se o endereço vazar

1. Confira na tela de integração da agenda se existe opção de redefinir o endereço. Não consegui confirmar isso.
2. Troque o endereço em `endereco.txt` pelo novo, ou remova o antigo se não houver como trocá-lo.
3. Rode o script de novo para atualizar o `eventos.json`.
4. Trate o endereço antigo como público: quem o tiver continua lendo a agenda.

## Limitações

- Evento que atravessa a meia-noite só aparece no dia de início. O conversor grava `fim_dia`, mas o widget não usa esse campo.
- Regra com ordinal em `BYDAY`, como `2MO`, vira só o dia da semana (`MO`). O número é ignorado, então vira "toda segunda".
- A leitura do `eventos.json` pelo widget dentro do Seelen ainda não foi testada em uso real.

## Teste

Dentro da pasta `seelen/widgets/agenda`, rode `python test_sincronizar.py`. A saída esperada é `test_sincronizar: OK`. Os dados do teste são inventados.
