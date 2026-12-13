# IU POKER

Jogo de Texas Hold'em para Android, desenvolvido em Unity.

## O que já está no repositório

- Cartas, baralho embaralhado e avaliador de mãos de 5 a 7 cartas.
- Mesa de 3 a 6 assentos, blinds, apostas, fold, check, call, raise e all-in.
- Controle de encerramento das rodadas e distribuição de pote principal/potes paralelos.
- Interface Unity em runtime com mesa verde, acabamento dourado, cartas comunitárias e botões.
- Modo local com o jogador e cinco bots controlados pelo jogo (seis lugares).
- Comando de editor para gerar a cena automaticamente.
- Smoke test no editor para validar baralho, distribuição, etapas e conservação das fichas.

## Criar a cena no Unity

1. Instale Unity Hub e uma versão Unity LTS com Android Build Support.
2. Crie um projeto Unity 2D chamado `IUPoker`.
3. Copie as pastas `Assets` e `Packages` deste repositório para o projeto.
4. Abra o projeto no Unity e aguarde a importação dos scripts.
5. No menu do editor, selecione **IU POKER > Build Table Scene**.
6. Abra `Assets/Scenes/PokerTable.unity` e pressione Play.

## Estado real do projeto

O código está em desenvolvimento. O modo local e a interface foram conectados no código, mas **ainda não foram compilados nem executados no Unity nesta sessão**. Portanto, não há APK pronto nem validação visual/funcional confirmada.

## Ainda pendente

- Testes automatizados das regras, especialmente all-ins, potes paralelos, empates e blinds.
- Ajustes de layout em diferentes resoluções e proporções de tela.
- Arte final, animações, sons e fluxo completo de menus.
- Multiplayer online com servidor autoritativo, reconexão e proteção contra trapaças.
- Build Android e testes em aparelho.
- Build WebGL e testes no navegador.
- Dinheiro real não faz parte desta versão; qualquer implementação futura depende de análise jurídica, licenças e controles de segurança.
