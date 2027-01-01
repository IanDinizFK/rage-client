# O que já foi medido em outros PCs

Teste **Achar o melhor**, ganho no FPS médio contra tudo desligado. Negrito = passou da margem daquele PC.

| PC | FPS base | Margem | Núcleos fixo | Flexível | Fixo + -threads | Flexível + -threads | Driver NVIDIA | Energia | Afastar programas |
|---|---|---|---|---|---|---|---|---|---|
| Ryzen 7 5800XT, RTX 5060 Ti | 492 | – | **+5,0%** | **+5,2%** | **+5,4%** | **+5,3%** | igual | igual | igual |
| Ryzen 7 5700X, RTX 5060, Windows 10 | 574 | 3,0% | **+5,3%** | **+6,3%** | **+6,1%** | **+6,0%** | +0,7% | -0,7% | +0,1% |
| Ryzen 7 5700U, vídeo integrado, notebook | 117 | 1,5% | +0,7% | **+2,5%** | +1,3% | +0,9% | não tem | +0,4% | +0,2% |

- Separar os núcleos ajudou nos dois Ryzen de 8 núcleos com placa dedicada. Os quatro jeitos empatam.
- No notebook o ganho é fraco: um jeito só passou da margem, com uma corrida. Precisa de outra medição.
- Repetido em 01/01/2027, o flexível deu +0,5% com duas corridas: igual. O +2,5% não se confirmou. Veja a seção do 5700U abaixo.
- Energia: os dois PCs de fora já usavam o plano de alto desempenho. Não diz nada sobre quem usa o Equilibrado.
- Ainda sem dados: Intel (híbrido ou não), X3D, 6 núcleos ou menos, placa dedicada AMD ou Intel.

## Ryzen 7 5700U com vídeo integrado, 01/01/2027

Notebook na tomada, 16 + 4 GB DDR4-3200, driver 26.12.1, plano de alto desempenho. CS2 em 1024x768, sem FSR, MSAA 2x, sombras dinâmicas ligadas. Mapa de benchmark aberto por script, com o mesmo mapa do app. Cada diferença é contra as 3 corridas sem ajuste da própria bateria. Nas 10 corridas sem ajuste, o FPS foi de 110,7 a 114,5.

| Teste | Corridas | FPS | Diferença no FPS | Diferença no 1% pior | Leitura |
|---|---|---|---|---|---|
| MSAA desligado | 2 | 133,2 | **+18%** | +14% | ajuda |
| MSAA, sombras dinâmicas e filtro no mínimo | 2 | 133,1 | **+18%** | +20% | ajuda, igual a só o MSAA |
| O de cima, com CPU até 3,5 GHz | 2 | 132,9 | **+18%** | +17% | o teto não somou nada |
| 800x600 | 2 | 135,9 | **+20%** | – | o vídeo pesa |
| 1280x960 com FSR Qualidade e gráfico no mínimo | 2 | 114,4 | +1% | +15% | igual no FPS |
| 1280x960 | 2 | 88,3 | **-21%** | -22% | piora |
| Núcleos, flexível | 2 | 113,9 | +0,5% | – | igual |
| CPU até 3,5 GHz | 2 + 2 | 114,1 | +2,2% e +0,5% | – | igual: não se repetiu |
| EPP 33 | 2 | 113,7 | +1,3% | – | igual |
| EPP 60 | 2 | 113,3 | +0,9% | – | igual |
| Plano Equilibrado | 2 | 111,2 | -1,0% | – | igual |
| CPU até 3 GHz | 2 | 109,9 | **-3%** | – | piora |
| CPU até 2,5 GHz | 2 | 104,2 | **-8%** | – | piora |
| CPU sem turbo | 2 | 89,8 | **-21%** | – | piora |

O 1% pior sem ajuste foi de 49,4 a 60,3, então diferenças pequenas nele não dizem nada.

Depois, já sem MSAA:

| Teste | Corridas | FPS | 1% pior | Watts | Leitura |
|---|---|---|---|---|---|
| Modo automático da Lenovo | 2 | 132,2 | 64,8 | 21 a 22 | base |
| Adrenalin: filtro de textura em Desempenho e otimização de superfície ligada | 1 | 128,5 | 65,6 | 21 | sem sinal de ganho, uma corrida só |
| O de cima, com o modo de desempenho da Lenovo (Fn+Q) | 5 | 132,5 | 68,4 | 24 a 25 | igual no FPS |

**Limite:** o vídeo. Baixar a resolução ou o MSAA subiu o FPS, com a GPU em 1900 MHz na maior parte do teste e perto de 65 °C. O chip ficava em 21 W, mas liberar 4 W a mais não mudou o FPS médio, então a energia não é o limite principal. A suspeita é a velocidade da RAM, com pentes de 16 + 4 GB. Isso ainda não foi provado.

## O que esses dados mudaram no app

- **4:3 esticada não aumenta a resolução.** Quem já joga em 4:3 menor que 1280x960 continua na sua. No 5700U, a troca custava 21%.
- **Raio-X avisa do MSAA em vídeo integrado.**
- **"CPU sem turbo" só é testado com clock base de 2,5 GHz ou mais.**

- **Desempenho não pesa mais do que o gráfico do jogador.** O 5700U usava FSR, e o preset desligava.
- **Comparar usa o mesmo gráfico dos dois lados quando o preset pesa mais que o do jogador.** No 5700X, o Competitivo subiu MSAA e sombras só no lado com otimização. A comparação deu -0,5%, e os núcleos sozinhos davam +5% a +6%.
- **PC sem NVIDIA:** os ajustes da NVIDIA são pulados sem erro, e o Raio-X não fala de Reflex.
- **Raio-X:** avisa de pentes de tamanhos diferentes e só pede Resizable BAR em placa que aceita.
