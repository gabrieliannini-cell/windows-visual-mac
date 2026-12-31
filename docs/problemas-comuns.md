# Problemas comuns

Cada entrada segue o formato sintoma, causa e solução. Quando a causa ou a solução não está confirmada, o texto diz isso.

## A barra não foi instalada

- **Sintoma:** o instalador avisa que o Seelen UI está em execução e pula a barra.
- **Causa:** os dois não rodam juntos.
- **Solução:** feche o Seelen, desligue o início automático nas configurações dele e rode o `INSTALAR.cmd` de novo. Se você instalou o vigia da versão antiga, remova antes (veja [o guia](mac.md#vindo-da-versão-200-ou-anterior)).

## A barra do Windows não voltou

- **Sintoma:** depois de sair, a barra de tarefas não aparece.
- **Solução:** reinicie o "Windows Explorer" no Gerenciador de Tarefas (Ctrl+Shift+Esc).

## Barra ou dock sumiram

- **Causa:** há uma janela maximizada ou em tela cheia cobrindo a tela. É intencional.
- **Solução:** pare o mouse na borda de cima (barra) ou de baixo (dock).

## A barra só mostra a bateria e um botão

- **Causa:** é o padrão.
- **Solução:** escolha os itens em [`barra.txt`](mac.md#arquivos-de-configuração).

## Widget não aparece ou mostra traços

- **Causa:** o script dele não está rodando ou ainda não gravou dados.
- **Solução:** confira o atalho `Visual Mac - ...` na pasta Inicializar. Veja [Consumo](consumo.md), [Limites do Claude](limites-claude.md) e [Agenda](agenda-google.md).

## Fundo animado não aparece

- **Causa:** o vídeo foi movido ou apagado, ou o Windows não tem o codec dele.
- **Solução:** escolha o vídeo de novo no menu do dock (um MP4 H.264 é o mais seguro) e veja `%LOCALAPPDATA%\VisualMac\mac.log`.

## Bolinhas não aparecem no Explorador

- **Sintoma:** as bolinhas da barra não aparecem sobre o Explorador de Arquivos.
- **Causa:** o Explorador responde "conteúdo" na barra de título, o que confunde a leitura da posição da janela.
- **Solução:** resolvido com a leitura da posição pelo DWM. Nenhum passo do usuário.

## Win+D ainda mostra a área de trabalho

- **Sintoma:** o atalho Win+D continua mostrando a área de trabalho.
- **Causa:** o atalho ainda está ativo no Windows.
- **Solução:** desativar o atalho com `DisabledHotkeys` e reiniciar.

## Fundo engasga ao repetir

- **Sintoma:** o fundo trava ou engasga quando o arquivo se repete.
- **Causa:** arquivo longo.
- **Solução:** não há correção confirmada no repositório. Usar um arquivo mais curto é a hipótese a testar.

## CPU alta com monitores ligados por adaptador USB

- **Sintoma:** uso de CPU alto quando os monitores estão ligados por adaptador USB.
- **Causa (suspeita, não comprovada):** a imagem desses adaptadores passa pela CPU, então um fundo animado custa mais.
- **Solução:** com o fundo parado, o uso da GPU caiu de 62% para 35% no computador do autor. A CPU caiu pouco. Veja [Notebook quente](calor.md).

## Tecla Windows sozinha não abre o Iniciar

- **Sintoma:** apertar só a tecla Windows não abre o menu Iniciar.
- **Causa:** comportamento intencional.
- **Solução:** não há. Não é bug.

## Tela do relógio pulada com NoLockScreen

- **Sintoma:** a tela de bloqueio com relógio é pulada, ou continua aparecendo mesmo com `NoLockScreen`.
- **Causa:** a opção `NoLockScreen`. Algumas edições do Windows podem ignorá-la.
- **Solução:** se a tela continuar aparecendo, confira a edição do Windows. Não há correção confirmada.

## Relógio não aparece na tela de senha

- **Sintoma:** o relógio não aparece na tela de senha.
- **Causa:** os programas deste projeto não rodam nessa tela.
- **Solução:** não há correção confirmada.

## Edge: desinstalador oficial recusa com código 93

- **Sintoma:** o desinstalador oficial do Edge para com o código 93.
- **Causa:** não confirmada no repositório.
- **Solução:** não remover o WebView2. Outros programas dependem dele.
