# Vídeo integrado: o que funciona

Pesquisa de 31/12/2026. O vídeo integrado usa a RAM como memória e, em notebook, divide os watts com a CPU.

| Ideia | O que achamos | No app |
|---|---|---|
| Reservar mais RAM para o vídeo (BIOS, UMA Frame Buffer Size) | O ganho varia com o jogo. Num Ryzen AI Max, de 4 para 8 ou 16 GB: Cyberpunk +10% a +17%, 3DMark +11% ([PCWorld](https://www.pcworld.com/article/2625637/boost-amds-ryzen-ai-max-performance-up-to-60-with-this-memory-trick.html)). O "até 60%" do título é de IA. Nenhum teste de CS2. | Raio-X mostra quanto está reservado e orienta. O app não mexe na BIOS |
| Variable Graphics Memory (AMD) | A mesma reserva, pelo Adrenalin, em Ryzen AI 300 ([Tom's Hardware](https://www.tomshardware.com/pc-components/cpus/amd-introduces-afmf-2-and-vgm-tech-to-boost-ryzen-ai-300-cpu-gaming-performance-afmf-2-offers-up-to-78-higher-frame-rates-in-cyberpunk-2077)). Os números publicados misturam geração de quadros | Raio-X orienta |
| Shared GPU Memory Override (Intel) | Opção do driver em Core Ultra. Sem medição de FPS que prove ganho ([PCGamesN](https://www.pcgamesn.com/intel/arc-gpu-vram-override)) | Raio-X cita |
| `DedicatedSegmentSize` no registro | Só muda o número que o driver informa. Não dá memória nem FPS ([nota da Intel](https://archive.org/download/downloadcenter.intel.com/downloadmirror.intel.com_Sept20th2019.tar/downloadmirror.intel.com%2F24965%2Feng%2FReleaseNotes_Supplement_Dedicated_Memory_Reporting.pdf)) | Fora |
| Dois pentes iguais | Ajuda, mas os números publicados variam muito e vêm de fontes fracas | Raio-X avisa |
| Segurar a CPU para sobrar energia para o vídeo | Faz sentido quando os dois dividem o limite. Não achamos medição no CS2, e pode piorar se a CPU for o limite | **Testado no PC da pessoa:** "CPU até 3 GHz" e "CPU sem turbo", em Achar o melhor |
| Subir o limite de watts (RyzenAdj) | Pede acesso direto ao hardware. Driver desse tipo, como o WinRing0, é marcado pelo Defender ([Microsoft](https://support.microsoft.com/en-us/windows/security/threat-malware-protection/microsoft-defender-antivirus-alert-vulnerabledriver-winnt-winring0)), e a FACEIT bloqueia drivers vulneráveis ([FACEIT](https://support.faceit.com/hc/en-us/articles/360014237259--Forbidden-driver-error-message-and-blocked-drivers)). Também esquenta mais | Fora |

Os dois testes de energia copiam o plano que a pessoa já usa, mudam só o teto da CPU e apagam a cópia no fim. Só aparecem em PC sem placa dedicada, e só ficam ligados se ajudarem.
