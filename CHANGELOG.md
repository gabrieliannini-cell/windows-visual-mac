# Changelog

## Ainda sem versão

- Versão para Ubuntu 24.04 ou mais novo, com GNOME, em `linux/`: instalador com `--simular` e `--desfazer`, dock, bolinhas, widgets e efeito gênio ([guia](docs/linux.md)).
- `limites.py`, `sincronizar.py` e `sons_mac.py` rodam também no Linux. No Windows, nada muda.

## 3.4.0 - 2026-12-31

- Ajustes do Visual Mac: opção para desligar a transparência das janelas, mudar a força e escolher os apps, sem reiniciar.
- Ajustes: cada widget liga e desliga separado, a barra de tarefas do Windows pode ficar visível, e as Bolinhas, os Gestos e o Som de teclas ganharam controles.
- Se o computador desligar de repente com a barra do Windows escondida, ela é devolvida na próxima abertura quando a opção de esconder está desligada.
- Bolinhas: nas janelas translúcidas não aparece mais um retângulo em volta delas. No Explorador e no Bloco de Notas, os botões do Windows ficam escondidos enquanto as Bolinhas estão abertas; na Calculadora e em outros apps da Loja, elas ficam em cima dos botões, um pouco maiores e mais espaçadas.

## 3.3.0 - 2026-12-31

- Janelas levemente translúcidas nos apps do Windows: Explorador de Arquivos, Calculadora, Bloco de Notas, Relógio, Loja e Configurações. Voltam ao normal quando o Visual Mac fecha, mesmo se ele cair. Ainda não há opção para desligar.
- Botões dos painéis mais arredondados.

## 3.2.3 - 2026-12-31

Só correções.

- Se o Windows começa a reiniciar e desiste (um programa trava o encerramento), o Visual Mac, as Bolinhas, os gestos, o som de teclas e os widgets de consumo e limites deixam de ser fechados antes da hora. Eles agora são os últimos da fila.
- Mac: os avisos do Windows são soltos antes de sair, para evitar uma queda rara ao fechar (0xc0020001). A queda não se repetiu nos testes, nem na versão antiga, então falta confirmar.
- O `mac.log` registra quando o programa abre e fecha.

## 3.2.2 - 2026-12-31

- Menu Iniciar, Agenda e Central de ajustes mais transparentes.
- Barra superior: some quando uma janela chega embaixo dos ícones da direita, por exemplo encaixada de um lado. Antes eles ficavam em cima dos botões dela.

## 3.2.1 - 2026-12-31

Só correções.

- SomTeclas: os sons não tocavam, porque eram maiores que o espaço reservado para eles.
- Ventoinha: corrigida a queda do programa ao sair; o retorno automático da suspensão não esquece mais que a tampa está fechada; um desligamento cancelado não deixa mais o controle parado.
- Menu Iniciar: fixados como o Edge passam a ser importados, sem repetir itens; corrigidos o nome de usuário com apóstrofo e o menu saindo da tela em telas baixas.
- Dock: um ícone que falhou ao carregar é tentado de novo.
- Central e Ajustes: o painel não volta mais ao topo sozinho, o botão não "desfaz" por um instante e "Abrir com o Windows" usa o caminho certo.
- Agenda: repetições como "2ª segunda do mês", "último dia útil" e "sexta 13" aparecem nos dias certos; um evento não suportado não derruba mais a sincronização.
- Desfazer: a limpeza continua depois de um item que falha e guarda o que falta para tentar de novo; o instalador encerra a ventoinha e apaga os eventos da agenda.
- Cursor: a cópia do cursor original passa a ficar em `~\CursorMac`.

## 3.2.0 - 2026-12-31

- Menu Iniciar próprio, no lugar do menu do Windows 11: busca, programas fixados (copiados do menu do Windows na primeira vez), todos os aplicativos, arquivos recentes e botão de energia. Abre pelo dock, pela tecla Windows e pelo gesto de juntar os dedos.
- Janela **Ajustes do Visual Mac**: abrir com o Windows, widgets, itens da barra, ordem do dock, ícones, fundo e tecla Windows, sem editar arquivos à mão. Fica no menu do botão direito do ícone Iniciar ou de uma faixa vazia do dock.
- `Mac.exe --iniciar` e `Mac.exe --ajustes` abrem as duas janelas no programa que já está aberto.
- Com os efeitos de transparência do Windows desligados, os painéis agora têm fundo opaco: antes aparecia de leve o texto da janela de trás.

## 3.1.0 - 2026-12-30

- Ícones próprios no dock para 17 programas do Windows: Explorador, Configurações, Bloco de Notas, Calculadora, Câmera, Captura, Relógio, Loja, Paint, Terminal, Fotos, Reprodutor, Gravador, Gerenciador de Tarefas, Segurança, Edge e Outlook. Os seus, em `icones.txt`, continuam valendo primeiro; `embutidos=nao` volta aos do Windows.
- Menos memória: depois de 20 segundos com a tela toda coberta, bloqueada ou suspensa, o vídeo de fundo é solto e volta de onde parou. No computador do autor, com um vídeo de 5760 px, caiu de 329 para 124 MB.
- O processo auxiliar que devolve a barra do Windows usa 12 MB, em vez de 26.
- Corrigido: a barra do Windows aparecia por até 2,7 segundos, por exemplo no Alt+Tab. Agora é escondida assim que aparece.

## 3.0.0 - 2026-12-30

Visual próprio completo. A opção com o Seelen UI saiu do projeto; ela continua na [versão 2.0.0](https://github.com/gabrieliannini-cell/windows-visual-mac/releases/tag/v2.0.0).

- `programas/Mac` ganhou central de ajustes, agenda (dia, semana e mês), widgets de consumo e de limites do Claude, eventos no calendário e fundo animado com um vídeo seu.
- Fonte Inter embutida (OFL 1.1).
- Os scripts dos widgets foram para `programas/Dados`; o `INSTALAR.cmd` oferece cada um e o `-Desfazer` remove.
- `barra.txt` escolhe os itens da barra e `icones\icones.txt` troca ícones.
- Removidos `seelen/`, `instalacao/`, `instalar-facil.ps1`, `ajustes/vigia-seelen.ps1` e o guia do Seelen.
- Quem usa a 2.0.0 atualiza baixando o projeto e rodando `INSTALAR.cmd`. Quem tinha o Seelen UI junto: veja [como atualizar](docs/mac.md#vindo-da-versão-200-ou-anterior), os dois não rodam juntos.

## 2.0.0 - 2026-12-30

O Seelen UI deixa de ser necessário.

- Barra, dock e calendário próprios (`programas/Mac`), num programa só, sem Seelen UI. O tema e os widgets do Seelen continuam no projeto, como opção.
- `INSTALAR.cmd`: dois cliques, ele detecta o computador, pergunta se está certo e oferece só o que serve. Tem `-Simular` e `-Desfazer`.
- Ventoinha: controle experimental para ThinkPads de 2008 a 2014 (`ThinkPad.exe`), pedido nos comentários do Instagram. Nunca foi testado em um ThinkPad de verdade.

## 1.6.0 - 2026-12-30

Feita a partir dos comentários no Instagram do projeto.

- Bolinhas usa menos memória em repouso: depois de 10 segundos sem animação, solta os buffers de vídeo do efeito gênio. No computador do autor, caiu de cerca de 74 MB para 36 MB. Durante a animação, o uso é o mesmo de antes.
- Ventoinha: `ventoinha.py verificar` mostra o modelo do notebook e diz se o driver responde, sem mexer na ventoinha. Argumento desconhecido agora mostra o uso, em vez de ligar o controle.
- Guia da ventoinha: o que se sabe sobre ThinkPads.
- Corrigido: o autoteste da ventoinha às vezes caía ao terminar.

## 1.5.1 - 2026-12-26

- Corrigido em `ajustes/tampa.ps1`: se o arquivo de hibernação do Windows era do tipo reduzido, fechar a tampa não hibernava. O script agora usa o tipo completo e confere antes de mudar a tampa.

## 1.5.0 - 2026-12-26

- Fechar a tampa hiberna o notebook (`ajustes/tampa.ps1`, opcional, admin), com `-Simular` e `-Desfazer`.
- Ventoinha: solta o modo máximo assim que a tampa fecha ou o Windows vai suspender ou hibernar.
- Corrigido em Gestos: a tecla Alt podia ficar presa e o teclado parecia parar de funcionar. Quem baixou a 1.4.0 deve atualizar.

## 1.4.0 - 2026-12-26

- Gestos (`programas/Gestos`, opcional): gestos de quatro dedos no estilo do Mac para touchpads ELAN antigos, que não são "de precisão". Não muda o registro nem o driver.

## 1.3.0 - 2026-12-26

- Instalação fácil (`instalar-facil.ps1`): tema e calendário no Seelen UI, sem administrador nem Python, com `-Desfazer`.
- README em inglês; o português completo está em `README.pt-BR.md`.
- Widget de calendário no idioma do Windows, em vez de só em português.
- `instalacao/desfazer.ps1` não desinstala mais o Seelen de quem já o tinha, e devolve a configuração e os atalhos anteriores.
- `instalacao/instalar.py` não exige mais Autodesk Fusion, Studio 2.0 nem `ok.json`.

## 1.2.1 - 2026-12-26

- Vigia do Seelen (`ajustes/vigia-seelen.ps1`, opcional): no login, abre a barra, o dock e os widgets se o Seelen falhar na primeira tentativa, e restaura janelas dele que ficaram minimizadas.
- Guia de problemas: barra e widgets que não aparecem depois de ligar o computador.

## 1.2.0 - 2026-12-25

- Widget "Consumo": uso de CPU, GPU e memória, e temperatura.
- Skill opcional para IAs em `skills/windows-visual-mac/`.
- Ventoinha: controle para alguns notebooks Lenovo, com modo sempre no máximo.
- Tema do Chrome com cores inspiradas no Safari (`chrome/tema-safari/`).
- Limpeza opcional do Windows, com simulação e desfazer (`ajustes/limpeza.ps1`).
- Guia "Notebook quente", com medidas do fundo parado e do limite de frequência.

## 1.1.1 - 2026-12-25

- Fundo animado não para mais com janela maximizada nem com o mouse parado (`Layered` em vez de `Video`).

## 1.1.0 - 2026-12-24

- Widget "Limites do Claude": uso da sessão e da semana, com horário de renovação.
- Calendário arrastável com o mouse; lembra a posição e volta ao canto se o monitor for desligado.

## 1.0.0 - 2026-12-24

Primeira versão publicada.

- Barra e dock no Seelen UI 2.9 com tema CSS próprio (`seelen/tema/`).
- Widgets: calendário, central de ajustes e agenda (com sincronização iCal opcional).
- Fundo animado do Congresso Nacional por dois scripts (`fundo/`); o vídeo original não é distribuído.
- Programa Bolinhas (botões estilo macOS e efeito gênio) e SomTeclas (som de digitação), em C#.
- Monitor de CPU e GPU em Python, com relatório em texto.
- Sons sintetizados, cursor com o tema apple_cursor (baixado à parte) e ajuste de animações.
- Scripts de instalação e desfazer com caminhos genéricos; alguns marcados como EXEMPLO.
- `llms.txt` na raiz, com resumo, pastas, ordem de instalação e limitações para outras IAs.
- Seção no README com texto pronto para colar em uma IA e resumo em inglês.
