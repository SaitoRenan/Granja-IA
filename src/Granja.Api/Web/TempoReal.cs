using Microsoft.AspNetCore.SignalR;

namespace Granja.Api.Web;

/// <summary>
/// O canal que fica aberto com o navegador. Só o servidor fala: <c>diaAvancou</c> e <c>alertaNovo</c>,
/// mandados por ServicoDeSimulacao. Não há nada aqui que o navegador possa chamar.
/// </summary>
public sealed class TempoReal : Hub;
