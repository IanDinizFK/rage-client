# O que vai no arquivo de "Exportar dados do teste"

O botão salva um arquivo de texto (`rage-client-dados-AAAA-MM-DD-HHMM.json`) no seu PC. **O app não envia nada.** Você abre o arquivo, confere e manda se quiser, por exemplo no Discord ou numa issue do GitHub. Trate o arquivo como público.

Ele serve para comparar PCs diferentes e descobrir por que um ajuste ajuda em um e não em outro.

## O que entra

| Parte | Conteúdo |
|---|---|
| `formato`, `versaoDoApp`, `gerado` | Versão do arquivo, versão do app e o dia em que foi salvo |
| `recado` | O texto que você escreveu, se escreveu |
| `pc.processador` | Modelo, núcleos, threads, tipos de núcleo, blocos de cache L3 e quais threads o app separa do jogo |
| `pc.placas` | Modelo, memória, versão e data do driver. Na NVIDIA, também o limite de energia e as linhas PCIe |
| `pc.memoria` | Total e, de cada pente, tamanho, tipo, velocidade e canal |
| `pc.sistema` | Versão do Windows, se é notebook, se está na tomada e há quantas horas está ligado |
| `pc.energia` | Plano de energia. Se o nome não for um dos conhecidos, vai "Outro plano" |
| `raioX`, `monitores` | Itens do Raio-X que mexem com FPS, resolução e Hz dos monitores |
| `ajustesDoWindows` | Como está cada ajuste que o app sabe mudar |
| `driverNvidia` | Quantos ajustes do driver já estão iguais aos do app e quais estão diferentes. Sem placa NVIDIA, só diz isso |
| `cs2` | Versão do jogo, tipo de disco, limite de FPS, opções de vídeo e opções de inicialização conhecidas |
| `opcoesDoApp` | O que estava ligado no app na hora de exportar |
| `medicoes`, `umaPorUma`, `telaEWindows` | FPS médio, 1% pior, margem, resultado e, em Comparar e na Comparação precisa, quais otimizações estavam ligadas |
| `partidas` | Minutos, FPS, 1% pior, engasgos e o suspeito |
| `pacoteWindows` | Quais ajustes do pacote foram ligados e as medições de antes e depois |

As medições dizem há quantas horas foram feitas (`haHoras`), e não a data e a hora. O que o app não conseguiu ler aparece como `naoDeuParaLer`, só com o tipo do erro.

## O que nunca entra

- Nome de usuário do Windows, nome do computador e caminhos de pastas.
- Steam ID, número ou nome da conta Steam.
- Endereço e senha de servidor.
- Endereço IP ou MAC.
- Número de série, chave do Windows, identificadores do hardware e do monitor.
- Lista de programas instalados ou abertos. Vai só a quantidade que abre com o Windows e se há outro otimizador aberto, sem o nome.
- E-mail, teclas configuradas e fuso horário.

Dois casos em que um nome poderia aparecer:

- **Suspeito de uma partida:** o nome só entra se for de um programa muito comum, como Discord, Chrome ou Windows Defender. Os outros viram "outro programa".
- **Opções de inicialização do CS2:** só entram as conhecidas, como `-novid` e `-threads 9`. As outras viram uma contagem.

## O seu recado

O app apaga do recado o que reconhece: seu nome de usuário, o nome do PC, a conta Steam, e-mail, IP, senha, caminhos de pastas e o servidor que está no app. No lugar fica `[removido]`. Ele não reconhece tudo, como um apelido ou um telefone. **Não escreva nada que você não publicaria.**

## Para quem mexe no código

Tudo está em `src/Export.cs`. A regra é entrar só o que está em lista conhecida. A limpeza do texto no final é a segunda barreira, não a primeira. Campo novo precisa entrar nesta página e em `tests/ExportTests.cs`. Se um campo mudar de nome ou de sentido, aumente `Format`.
