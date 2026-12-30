# Design do RAGE CLIENT

Irmão do MIXRAGE num PC, não no servidor. Vêm de lá: o laranja da C4, os cinzas de fumaça, o osso, a Big Shoulders, o mascote, o mural e o placar gigante. O que é novo aqui: a barra de baixo, o pente e a abertura.

## Ideia

- **Uma ação por tela, sempre no mesmo lugar.** O botão laranja fica no canto de baixo, à direita, e é o próximo passo daquela página. O texto ao lado diz o que acontece no clique.
- **O pente** mostra as otimizações como balas: osso = pronta, laranja = entrou, amarela = entrando, contorno = desligada, vermelha = falhou. Nas medições, cada bala é uma corrida.
- **O placar é o elemento memorável.** O lado que venceu acende inteiro. Dentro da variação normal, ninguém acende e o texto é "Empate" ou "Sem diferença".

## Cores (`src/Main.xaml`)

| Token | Hex | Uso |
|---|---|---|
| `S950` | `#0E1417` | fundo, e texto sobre laranja ou osso |
| `S900` / `S850` / `S800` | `#151E22` / `#1C272C` / `#233036` | superfície, superfície ligada ou por cima, botão comum |
| `S700` / `S600` | `#2A383E` / `#3A4B52` | borda e botão apagado, opção escolhida |
| `S500` | `#56676E` | só traço e ícone. Nunca texto |
| `S400` | `#8FA3AB` | texto secundário |
| `Bone` | `#E8E4DA` | texto, e o lado "sem otimização" quando ele vence |
| `C4` | `#FF6B1A` | a ação da tela, o que está ligado, o lado "com otimização" |
| `Ember` | `#FFB347` | em andamento, aviso, foco do teclado |
| `Gain` / `Blood` | `#4ADE80` / `#FF6472` | ajuda e certo / piora, falha e erro |

Texto tem contraste de pelo menos 4,5:1. Cor nunca vai sozinha: resultado tem ícone e palavra.

## Tipografia

- **Big Shoulders Display Black:** títulos (76 em Jogar, 44 nas outras), números (150 no placar, 64 a 72 nos menores), ação principal (32).
- **Archivo:** 16 nas explicações principais, 15 e 14 no resto, 13 em dica. Números tabulares.
- Só a primeira letra maiúscula. Fonte mono só para mostrar o arquivo exportado.

## Layout

- Topo: Jogar, Otimizações (duas abas), Medir FPS e Raio-X. Atividade e exportar abrem num painel à direita.
- Otimizações em duas colunas: o que é recomendado e o que só fica se ajudar neste PC.
- Mínimo 1000 x 680. Em janela grande, páginas e barra crescem juntas até 1,3 (`Fit`).
- Raios: 16 na barra, 14 no placar, 10 em linha e grupo, 8 em botão. Só a ação principal tem canto cortado, como o M do MIXRAGE.
- Sem sombra e sem desfoque: a profundidade vem dos cinzas.

## Movimento (`src/Move.cs`, `src/Opening.cs`)

| Quando | O que se move | Tempo |
|---|---|---|
| Abrir o app | O pavio chega ao botão, a explosão toma a janela, e o laranja volta a ser o botão | 1,75 s, clique ou tecla pula |
| Trocar de página | Vem 32 px do lado para onde o marcador andou | 220 ms |
| Preparar | Os passos entram em sequência. A cada um pronto, o ícone e a bala confirmam | 220 e 320 ms |
| Fim da medição | Os números contam e o lado vencedor acende | 700 e 420 ms |
| Uma por uma | A barra nova cresce a partir do zero | 420 ms |
| Painel e confirmação | Entram com o fundo escurecendo, saem mais rápido | 320 e 220 ms |
| Clique e chave | O botão afunda 3%, a chave desliza | 140 e 180 ms |

Curvas: `Out` (.23, 1, .32, 1) para entrar, `InOut` (.77, 0, .175, 1) para mudar de lugar, `Panel` (.32, .72, 0, 1) para painel.

**Regra dura:** nada se repete. Com o CS2 aberto, a janela minimizada ou os efeitos de animação do Windows desligados, `Move.On` é falso e tudo aparece no estado final. O valor final já está no elemento antes de animar, então pular uma animação nunca quebra a tela. O único relógio é o de 2 segundos.

## Fazer e não fazer

- Fazer: dizer o que muda, quanto demora e como desfazer. Pôr o aviso de segurança à vista na linha e repetir antes de aplicar.
- Fazer: estado vazio com o que vai aparecer ali e como.
- Não fazer: dois botões laranja na mesma tela, animação em laço, sombra ou desfoque animado, "boost", promessa de FPS.
- Não fazer: `MessageBox`. A exceção é o aviso de que o app já está aberto.

## Conferir em imagem

`build.ps1 -Preview -Out x.exe` e depois `x.exe --shot foto.png pagina [estado] [quadro=0.2] [tam=1000x680] [dpi=144] [foco=Go]`. `abertura 0.45` desenha a abertura nesse instante. `x.exe --preview` abre a janela com dados de exemplo, sem aplicar nem salvar. Os estados estão em `src/Preview.cs`.
