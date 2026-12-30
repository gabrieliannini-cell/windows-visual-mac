# Barra e dock próprios (sem Seelen UI)

`programas/Mac` desenha a barra de cima, o dock e o calendário sem precisar do Seelen UI. É um programa só, em C#, que compila com o que já vem no Windows. No computador do autor usou cerca de 68 MB de memória e menos de 1% de um núcleo parado.

## Instalar

1. [Baixe o projeto](https://github.com/gabrieliannini-cell/windows-visual-mac/archive/refs/heads/main.zip) e extraia.
2. Dê dois cliques em `INSTALAR.cmd`.

O instalador mostra o modelo do seu computador, pergunta se está certo e oferece só as partes que servem para ele. Nada é instalado sem você responder. Barra, dock, Bolinhas e gestos não pedem administrador.

- `INSTALAR.cmd -Simular` só mostra o que ele faria.
- `INSTALAR.cmd -Desfazer` remove o que ele instalou. O arquivo com os seus programas fixados fica.

O Seelen UI e esta barra não convivem: com ele aberto, o instalador pula a barra. Feche o Seelen e desligue o início automático nas configurações dele antes.

## Usar

- **Dock:** clique abre, traz para a frente ou minimiza. O botão direito fixa, remove, abre outra janela ou fecha. Com uma janela maximizada, o dock e a barra se escondem: encoste o mouse na borda da tela para trazê-los.
- **Programas fixados:** também ficam em `%LOCALAPPDATA%\VisualMac\dock.txt`, um por linha.
- **Barra:** mostra o programa em uso, som, rede, bateria, data e hora. Clicar nos ícones abre as configurações rápidas do Windows; clicar na data abre as notificações. O botão direito nos ajustes mostra a bandeja e a opção de sair.
- **Calendário:** arraste para onde quiser; ele lembra a posição.
- **Sair:** `Mac.exe --sair`. `Mac.exe --com-barra` mantém a barra de tarefas do Windows à vista.

## A barra de tarefas do Windows

Enquanto o programa está aberto, a barra do Windows fica escondida e em "ocultar automaticamente". Ao sair, ela volta ao modo de antes. Um segundo processo do `Mac.exe` cuida disso se o primeiro travar.

Se ela não voltar, rode `Mac.exe --sair` de novo. Se ainda assim não aparecer, reinicie o "Windows Explorer" no Gerenciador de Tarefas (Ctrl+Shift+Esc).

## O que ele não faz

- A barra e o dock aparecem só no monitor principal.
- Não há central de ajustes, agenda nem os outros widgets do Seelen. O fundo animado também depende dele.
