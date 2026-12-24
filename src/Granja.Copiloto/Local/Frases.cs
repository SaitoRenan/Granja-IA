using Granja.Copiloto.Ferramentas;
using Granja.Dominio;
using static Granja.Copiloto.Ferramentas.Escrita;

namespace Granja.Copiloto.Local;

/// <summary>Os modelos de frase do modo local. Só usam número que a ferramenta leu.</summary>
internal static class Frases
{
    private const string Veterinario = " Com suspeita de doença, chame o veterinário.";

    public static string Resumo(RespostaDaFerramenta lida)
    {
        var r = (ResumoGranja)lida.Dados!;
        var comAlerta = r.Galinheiros.Where(g => g.AlertaAberto).OrderByDescending(g => g.Risco).Take(3)
            .Select(g => $"{g.Codigo} (risco {Chance(g.Risco)}, talvez {Nome(g.CausaProvavel)})").ToList();

        return $"Em {Data(r.Dia)} a granja teve {Numero(r.Ovos)} ovos ({Numero(r.Caixas, 1)} caixas), produção de " +
            $"{Porcento(r.Producao)}; a média dos 7 dias anteriores era {Porcento(r.ProducaoSemanaAnterior)}. Aves mortas: {Numero(r.Mortas)}. " +
            $"Lançaram o dia {r.GalinheirosComRegistro} de {r.GalinheirosTotal} galinheiros. Alertas abertos: {r.AlertasAbertos}. " +
            (comAlerta.Count == 0
                ? "Nenhum galinheiro com alerta agora."
                : $"A rede acha que merecem atenção: {string.Join(", ", comAlerta)}.");
    }

    public static string Diagnostico(RespostaDaFerramenta diagnostico, RespostaDaFerramenta detalhe)
    {
        var d = (Diagnostico)diagnostico.Dados!;
        var ultimo = ((DetalheGalinheiro)detalhe.Dados!).Dias.MaxBy(x => x.Dia)!;
        var medido = $"{d.Galinheiro}: produção de 3 dias em {Porcento(ultimo.Producao3d)}; o esperado para a idade é {Porcento(ultimo.Esperado)}. ";
        if (d.Risco < d.Limiar)
            return medido + $"A rede não vê sinal claro de problema: risco de {Chance(d.Risco)}, e ela só avisa a partir de {Chance(d.Limiar)}.";

        var pesou = d.Contribuicoes.OrderByDescending(c => c.Peso).Take(2).Select(c => $"{c.Medida}: {c.Observacao}");
        return medido +
            $"A rede acha que a causa é {Nome(d.CausaProvavel)}, com risco de {Chance(d.Risco)}. É palpite, não certeza. " +
            $"O que mais pesou: {string.Join("; ", pesou)}. " +
            $"Para ter certeza, confira: {string.Join("; ", d.OQueConferir)}." +
            (d.CausaProvavel == Causa.Doenca ? Veterinario : "");
    }

    public static string Previsao(RespostaDaFerramenta lida)
    {
        var p = (Previsao)lida.Dados!;
        var (primeiro, ultimo) = (p.Pontos[0], p.Pontos[^1]);
        return $"{p.Galinheiro}: a rede prevê {Porcento(primeiro.P50)} de produção em {Data(primeiro.Dia)} e " +
            $"{Porcento(ultimo.P50)} em {Data(ultimo.Dia)}. Nesse último dia deve ficar entre {Porcento(ultimo.P10)} e " +
            $"{Porcento(ultimo.P90)}, 8 vezes em cada 10. É palpite: vale enquanto nada mudar no galinheiro.";
    }

    public static string Alertas(RespostaDaFerramenta lida)
    {
        var alertas = (IReadOnlyList<AlertaVista>)lida.Dados!;
        if (alertas.Count == 0) return "Nenhum alerta aberto agora.";

        var lista = alertas.Take(5).Select(a =>
            $"{a.Galinheiro} desde {Data(a.AbertoEm)} (risco {Chance(a.Risco)}, talvez {Nome(a.Causa)})");
        return $"Alertas abertos: {alertas.Count}. {string.Join("; ", lista)}" +
            (alertas.Count > 5 ? "; os outros estão na tela de alertas." : ".") +
            " A causa é palpite da rede: confira no galinheiro.";
    }

    public static string OQueResolveu(RespostaDaFerramenta lida, string? galinheiro)
    {
        var chamados = (IReadOnlyList<ChamadoVista>)lida.Dados!;
        if (chamados.Count == 0) return "Ainda não há chamado resolvido sobre isso.";

        var escolhido = chamados.FirstOrDefault(c => c.Galinheiro == galinheiro);
        var aviso = galinheiro is not null && escolhido is null ? $"Não achei um chamado do {galinheiro} entre os últimos. " : "";
        var c = escolhido ?? chamados[0];
        return aviso + $"O mais recente foi no {c.Galinheiro}, resolvido em {Data(c.ResolvidoEm!.Value)}. " +
            $"O problema anotado foi \"{c.Titulo}\" e a solução anotada foi \"{c.Solucao ?? "nenhuma"}\"." +
            (c.Causa == Causa.Doenca ? Veterinario : "");
    }

    public static string Comparacao(RespostaDaFerramenta lida)
    {
        var linhas = ((IReadOnlyList<DetalheGalinheiro>)lida.Dados!).Select(d =>
            $"{d.Atual.Codigo}: {Porcento(d.Atual.Producao3d)} de produção, esperado {Porcento(d.Atual.Esperado)}, " +
            $"água {Numero(Media(d.Dias.Select(x => x.MlPorAve)))} ml por ave, " +
            $"ração {Numero(Media(d.Dias.Select(x => x.GramasPorAve)))} g por ave, risco {Chance(d.Atual.Risco)}.");
        return string.Join("\n", linhas) + "\nÁgua e ração são a média dos últimos 7 dias. O risco é palpite da rede.";
    }
}
