using Granja.Gerador;

try
{
    var opcoes = Opcoes.Ler(args);
    return GeradorDeDados.Gerar(opcoes, Console.Out);
}
catch (ArgumentException erro)
{
    Console.Error.WriteLine(erro.Message);
    Console.Error.WriteLine(Opcoes.Ajuda);
    return 1;
}
