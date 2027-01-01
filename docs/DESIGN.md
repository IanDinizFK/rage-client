# Design do RAGE CLIENT

Irmão do MIXRAGE num PC, não no servidor. Vêm de lá: o laranja da C4, os cinzas de fumaça, o osso, a Big Shoulders, o mascote, o mural e o placar gigante. O que é novo aqui: a barra de baixo, o pente e a abertura.

## Ideia

- **Uma ação por tela, sempre no mesmo lugar.** O botão laranja fica no canto de baixo, à direita, e é o próximo passo daquela página. O texto ao lado diz o que acontece no clique.
- **O pente** mostra as otimizações como balas: osso = pronta, laranja = entrou, amarela = entrando, contorno = desligada, vermelha = falhou. Nas medições, cada bala é uma corrida.
- **O placar é o elemento memorável.** O lado que venceu acende inteiro. Dentro da variação normal, ninguém acende e o texto é "Empate" ou "Sem diferença".

## Simples primeiro

O jogador não precisa entender de Windows. O caminho é um só: testar uma vez, usar o melhor, jogar.

- **O aviso do melhor** fica no alto de Jogar e de Otimizações e responde "já está com o melhor para mim?". Tem um só estado por vez: falta testar, falta usar o resultado, parou no meio, ou já usa. O botão dele é comum, nunca laranja.
- **O teste não muda nada sozinho.** Quando acaba, o botão laranja vira **Usar o melhor**, e ele mostra a lista do que vai ligar e desligar antes do sim. Depois, o botão laranja vira **Jogar**.
- **Avançado** é um link, com o mesmo nome em Otimizações e em Medir FPS. Fecha de novo quando o app abre. Uma opção escondida que esteja em uso aparece: Servidor, Comparação precisa, Tela e Windows e as abas quando há pacote ligado.
- Opção nova começa em Avançado. Só sobe se todo jogador precisar dela, ou se o teste não puder decidir.
- Nunca vão para Avançado: aviso de segurança, FACEIT e Desfazer tudo.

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
| `Ice` / `Fade` | `#7CC9E0` / rosa a amarelo | identidade das redes de servidor (PRACC / Fire Games), só no selo, na faixa e no desenho |

Texto tem contraste de pelo menos 4,5:1. Cor nunca vai sozinha: resultado tem ícone e palavra.

## Tipografia

- **Big Shoulders Display Black:** títulos (76 em Jogar, 44 nas outras), números (150 no placar, 64 a 72 nos menores), ação principal (32).
- **Archivo:** 16 nas explicações principais, 15 e 14 no resto, 13 em dica. Números tabulares.
- Só a primeira letra maiúscula. Fonte mono só para mostrar o arquivo exportado.

## Layout

- Topo: Jogar, Treinar, Otimizações, Medir FPS e Raio-X. Atividade e exportar abrem num painel à direita.
- Jogar: o aviso do melhor, por onde abrir e um resumo da imagem. Gráficos, tela e vibrance abrem em Mudar.
- Otimizações: uma linha para cada uma que entra no jogo, com o que o teste achou. Em Avançado, as chaves em duas colunas (recomendadas, e as que só ficam se ajudarem) e as abas.
- Medir FPS: Achar o melhor, Comparar e Minhas partidas. Os quatro jeitos de prender os núcleos aparecem numa linha só. Em Avançado, separados.
- Treinar: um palco à esquerda mostra o treino escolhido, e os cards com imagem ficam à direita. Nunca em lista. Cada desenho mostra o que se treina (`Scene.cs`), e as cores valem o mesmo que no resto: osso é o jogador, laranja é o acerto.
- Cada rede tem símbolo, cor e o forte dela: PRACC é o velocímetro ("Bom de FPS"), Fire Games é a chama e a faca pintada ("Skins e facas"). Aparece na faixa, em cada card e no palco. Os desenhos são nossos, sem logo de ninguém. "Bom de FPS" fala do servidor e é a experiência do dono, não uma medição.
- Granadas: o palco é o radar do jogo. Smoke é osso, flash é amarela, molotov é vermelha e HE é verde, sempre com símbolo. Laranja é só a escolhida: a linha e a seta de onde se joga.
- Servidores ao vivo: o card tem a foto do mapa de agora e quantos jogam. Cheio, com senha ou sem resposta fica apagado e com a palavra. A ordem só muda ao abrir ou em Atualizar, para nenhum card fugir do mouse.
- As fotos dos mapas oficiais são lidas do CS2 instalado, em segundo plano. Nenhuma imagem da Valve vai no app. Sem elas, fica o mural.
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
| Achar o melhor | A barra nova cresce a partir do zero | 420 ms |
| Escolher um treino | O palco troca com um corte na diagonal, como o do placar, e a cena roda uma vez | 420 ms e 1,2 s |
| Card de treino | Com o mouse ou o teclado, a cena roda uma vez e a foto aproxima 8% | 0,9 s e 320 ms |
| Palco com foto | A foto acompanha o mouse até 7 px | junto com o mouse |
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

`build.ps1 -Preview -Out x.exe` e depois `x.exe --shot foto.png pagina [estado] [quadro=0.2] [tam=1000x680] [dpi=144] [foco=Go]`. `abertura 0.45` desenha a abertura nesse instante. `x.exe --preview` abre a janela com dados de exemplo, sem aplicar nem salvar. Os estados estão em `src/Preview.cs`. Os principais:

- `jogar`: `primeira`, `falta`, `metade`, `mudar`, `medir`, `aberto`, `faceit`, `fim`
- `otim`: `falta`, `nunca`, `nada`, `faceit`, `usar`, `avancado`, `fechado`
- `medir`: `usar`, `aplicar`, `melhor`, `metade`, `nunca`, `meio`, `avancado`, `win`, `comparar`, `partidas`

A foto não depende das opções salvas nem de o CS2 estar aberto neste PC.
