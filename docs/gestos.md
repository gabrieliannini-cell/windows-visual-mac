# Gestos de quatro dedos (touchpads ELAN antigos)

O programa `programas/Gestos` dá gestos parecidos com os do Mac a notebooks com touchpad ELAN que **não** é "de precisão".

Se em Configurações > Bluetooth e dispositivos > Touchpad você já encontra "Gestos de quatro dedos", use a tela do Windows: você não precisa deste programa.

## Os gestos

| Quatro dedos | O que faz |
|---|---|
| Para cima | Visão de tarefas (como o Mission Control) |
| Para baixo | Fecha a visão de tarefas; fora dela, mostra as janelas abertas |
| Para a esquerda | Próxima área de trabalho |
| Para a direita | Área de trabalho anterior |
| Juntar os dedos | Menu Iniciar (o do Visual Mac, se estiver aberto) |
| Separar os dedos | Mostra a área de trabalho; repita para trazer as janelas de volta |

Os gestos de um, dois e três dedos continuam com o driver da ELAN.

## Usar

1. Rode `programas\Gestos\compilar.cmd`. Ele cria o `Gestos.exe` na mesma pasta.
2. Abra o `Gestos.exe`. Não precisa de administrador e não aparece janela.
3. Para abrir junto com o Windows, aperte Win+R, digite `shell:startup` e coloque ali um atalho para o `Gestos.exe`.

## Desfazer

Rode `Gestos.exe --sair` e apague o atalho, se criou. O programa não muda o registro, o driver nem os arquivos do Windows.

## O que ele lê

- A posição dos dedos no touchpad.
- Os atalhos que outros programas enviam. Enquanto há quatro dedos no touchpad, e até 0,4 segundo depois, ele segura esses atalhos para o driver não repetir a ação.
- O driver da ELAN às vezes aperta Alt com três dedos e esquece de soltar quando o quarto encosta. O programa solta essa tecla. A versão 1.4.0 não fazia isso, e o teclado podia parecer travado: se acontecer, aperte e solte o Alt esquerdo e atualize.
- As teclas que você digita passam direto: ele não guarda nem envia nada.

## Limites

- Testado em um notebook só (ELAN0633).
- Com uma janela aberta como administrador na frente, os gestos podem não funcionar.
- Muito ou pouco sensível? Mude `Passo`, `Junta` e `Separa` no começo do `Gestos.cs` e compile de novo.
