using Granja.Copiloto;

namespace Granja.Testes.Copiloto;

public class ConversaTestes
{
    private static MensagemDoCopiloto Pessoa(string texto) => new(MensagemDoCopiloto.Pessoa, texto);
    private static MensagemDoCopiloto Copiloto(string texto) => new(MensagemDoCopiloto.Copiloto, texto);

    [Fact]
    public void Resposta_antiga_longa_e_cortada_em_vez_de_travar_a_conversa()
    {
        // Quem escreveu a resposta longa foi o copiloto. A pessoa não tem como "escrever mais curto".
        var (mensagens, erro) = Conversa.Preparar([Pessoa("Como foi o mês?"), Copiloto(new string('a', 7000)), Pessoa("E o B4?")]);

        Assert.Null(erro);
        Assert.Equal(["Como foi o mês?", new string('a', 4000), "E o B4?"], mensagens.Select(m => m.Texto));
    }

    [Fact]
    public void Pergunta_longa_demais_e_recusada()
    {
        var (mensagens, erro) = Conversa.Preparar([Pessoa(new string('a', 4001))]);

        Assert.Empty(mensagens);
        Assert.Contains("mais curto", erro);
    }
}
