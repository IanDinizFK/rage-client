# O que já foi medido em outros PCs

Teste **Achar o melhor**, ganho no FPS médio contra tudo desligado. Negrito = passou da margem daquele PC.

| PC | FPS base | Margem | Núcleos fixo | Flexível | Fixo + -threads | Flexível + -threads | Driver NVIDIA | Energia | Afastar programas |
|---|---|---|---|---|---|---|---|---|---|
| Ryzen 7 5800XT, RTX 5060 Ti | 492 | – | **+5,0%** | **+5,2%** | **+5,4%** | **+5,3%** | igual | igual | igual |
| Ryzen 7 5700X, RTX 5060, Windows 10 | 574 | 3,0% | **+5,3%** | **+6,3%** | **+6,1%** | **+6,0%** | +0,7% | -0,7% | +0,1% |
| Ryzen 7 5700U, vídeo integrado, notebook | 117 | 1,5% | +0,7% | **+2,5%** | +1,3% | +0,9% | não tem | +0,4% | +0,2% |

- Separar os núcleos ajudou nos dois Ryzen de 8 núcleos com placa dedicada. Os quatro jeitos empatam.
- No notebook o ganho é fraco: um jeito só passou da margem, com uma corrida. Precisa de outra medição.
- Energia: os dois PCs de fora já usavam o plano de alto desempenho. Não diz nada sobre quem usa o Equilibrado.
- Ainda sem dados: Intel (híbrido ou não), X3D, 6 núcleos ou menos, placa dedicada AMD ou Intel.

## O que esses dados mudaram no app

- **Desempenho não pesa mais do que o gráfico do jogador.** O 5700U usava FSR, e o preset desligava.
- **Comparar usa o mesmo gráfico dos dois lados quando o preset pesa mais que o do jogador.** No 5700X, o Competitivo subiu MSAA e sombras só no lado com otimização. A comparação deu -0,5%, e os núcleos sozinhos davam +5% a +6%.
- **PC sem NVIDIA:** os ajustes da NVIDIA são pulados sem erro, e o Raio-X não fala de Reflex.
- **Raio-X:** avisa de pentes de tamanhos diferentes e só pede Resizable BAR em placa que aceita.
