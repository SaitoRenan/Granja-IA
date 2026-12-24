// Lê a resposta do copiloto enquanto ela chega. O EventSource do navegador só faz GET,
// e a conversa vai por POST, então o fluxo é lido aqui na mão.

/** Junta pedaços de texto e devolve só os eventos que já chegaram inteiros. */
export function criarLeitor() {
  let resto = "";
  return (pedaco) => {
    resto = (resto + pedaco).replace(/\r\n/g, "\n");
    const blocos = resto.split("\n\n");
    resto = blocos.pop();
    return blocos.map(lerEvento).filter(Boolean);
  };
}

function lerEvento(bloco) {
  let nome = "message";
  const dados = [];
  for (const linha of bloco.split("\n")) {
    if (linha.startsWith("event:")) nome = linha.slice(6).trim();
    else if (linha.startsWith("data:")) dados.push(linha.slice(5).replace(/^ /, ""));
  }
  return dados.length ? { nome, dados: JSON.parse(dados.join("\n")) } : null;
}

export async function* lerEventos(corpo) {
  const leitor = corpo.pipeThrough(new TextDecoderStream()).getReader();
  const juntar = criarLeitor();
  try {
    while (true) {
      const { done, value } = await leitor.read();
      if (done) return;
      yield* juntar(value);
    }
  } finally {
    leitor.cancel().catch(() => {});
  }
}
