# Problemas comuns

Cada entrada segue o formato sintoma, causa e solução. Quando a causa ou a solução não está confirmada, o texto diz isso.

## Barra e dock somem por 15 a 40 segundos

- **Sintoma:** a barra e o dock desaparecem logo depois de reinstalar o visual.
- **Causa:** o Seelen está reiniciando.
- **Solução:** esperar de 15 a 40 segundos. Não é erro.

## Barra e widgets não aparecem depois de ligar o computador

- **Sintoma:** depois do login, a barra, o dock e os widgets demoram mais de um minuto ou não aparecem.
- **Causa:** o serviço do Seelen às vezes não consegue abrir a interface na primeira tentativa, e só tenta de novo cerca de 30 segundos depois. No computador do autor, tudo ficou pronto em 78 segundos num login assim, contra 25 nos normais. O log do Seelen não diz por que a primeira tentativa falhou. O WebView2 tinha sido atualizado minutos antes, mas isso não foi comprovado como causa.
- **Como conferir:** procure `Seelen UI is not running (failure #1/5)` em `%LOCALAPPDATA%\com.seelen.seelen-ui\logs\SLU Service.log`.
- **Solução:** copie `ajustes\vigia-seelen.ps1` para uma pasta fixa e rode com `-Instalar`. A cada login ele vigia por 2 minutos, abre o Seelen se ele ficar 8 segundos fora do ar e restaura janelas minimizadas. Para tirar, rode com `-Remover`.
- **Na hora, sem o vigia:** abra o Seelen UI pelo menu Iniciar.

## Faixa vazia no topo em tela cheia

- **Sintoma:** aparece uma faixa vazia no topo quando um programa está em tela cheia.
- **Causa:** a barra está reservando espaço na tela.
- **Solução:** usar `hideMode` como `On-Overlap`.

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
- **Causa:** não confirmada. Provavelmente o widget não roda nessa tela.
- **Solução:** não há correção confirmada.

## Edge: desinstalador oficial recusa com código 93

- **Sintoma:** o desinstalador oficial do Edge para com o código 93.
- **Causa:** não confirmada no repositório.
- **Solução:** não remover o WebView2. O Seelen UI depende dele.

## Fundo parado quando o notebook está na bateria

- **Sintoma:** o vídeo congela ao tirar o carregador.
- **Causa:** o Seelen UI entra em modo de economia na bateria e pausa o fundo.
- **Solução:** em `%APPDATA%\com.seelen.seelen-ui\settings.json`, defina `"performanceMode": {"default": "Disabled", "onBattery": "Disabled", "onEnergySaver": "Disabled"}` e reinicie o Seelen UI. Em troca, a bateria pode durar menos.

## Fundo para com janela maximizada ou mouse parado

- **Sintoma:** o vídeo congela quando uma janela cobre a tela ou depois de 3 minutos sem mexer o mouse.
- **Causa:** o Seelen UI 2.9 pausa fundos do tipo `Video` nesses dois casos. Com um vídeo só para todos os monitores (`Extend`), uma janela maximizada pode parar tudo.
- **Solução:** cadastrar o vídeo como `Layered`, que não recebe a ordem de pausar. O `instalar.py` já faz isso. Para ajustar à mão, troque o `metadata.yml` da pasta `%APPDATA%\com.seelen.seelen-ui\wallpapers\congresso` por este, com o seu usuário no caminho, e reinicie o Seelen UI:

  ```yaml
  id: '@gabriel/congresso'
  metadata:
    displayName: Congresso Nacional
    description: 'Video: Joao Pavese, Pexels 30179035'
  type: Layered
  thumbnailFilename: natural.jpg
  html: '<video autoplay loop muted playsinline preload="auto" src="http://asset.localhost/C%3A%5CUsers%5CSEU_USUARIO%5CAppData%5CRoaming%5Ccom.seelen.seelen-ui%5Cwallpapers%5Ccongresso%5Cnatural_longo.webm"></video>'
  css: 'video { position: absolute; inset: 0; width: 100%; height: 100%; object-fit: cover; }'
  ```

- **Custo:** o vídeo usa a placa de vídeo o tempo todo, inclusive na bateria.
