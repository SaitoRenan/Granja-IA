// Ícones desenhados para este projeto, em uma grade de 24 por 24, só com traço.
import { svg } from "./dom.js";

const TRACOS = {
  agua: "M12 3.5c3.4 4 5.8 7 5.8 10.3a5.8 5.8 0 0 1-11.6 0C6.2 10.5 8.6 7.5 12 3.5zM9.3 14.5a2.9 2.9 0 0 0 2.4 2.7",
  calor: "M10 13.6V5.5a2.2 2.2 0 0 1 4.4 0v8.1a4.3 4.3 0 1 1-4.4 0zM12.2 9v7.5M18 6h2.5M18 10h2.5",
  doenca: "M3 12.5h4l2.2-5.5 4 11 2.6-5.5H21",
  racao: "M7.5 4h9l-1.3 3.5c2.6 1.7 4 4.3 4 7.3 0 3.7-2 5.7-5.2 5.7H10c-3.2 0-5.2-2-5.2-5.7 0-3 1.4-5.6 4-7.3zM8.8 7.5h6.4M10 14.5h4",
  luz: "M9.2 16.5c-1.9-1.2-3-3-3-5.3a5.8 5.8 0 0 1 11.6 0c0 2.3-1.1 4.1-3 5.3zM9.5 19.5h5M10.8 16.3v-4l1.2 1 1.2-1v4",
  acaro: "M12 8c2.7 0 4.5 2.2 4.5 5s-1.8 5-4.5 5-4.5-2.2-4.5-5S9.3 8 12 8zM10 8.3 8.8 5.5M14 8.3l1.2-2.8M7.6 11.5 4 10M7.6 14.5 4 16.5M16.4 11.5 20 10M16.4 14.5l3.6 2",
  alerta: "M12 4 21 19.5H3zM12 10v4.5M12 17v.2",
  olho: "M2.8 12C5 8 8.2 6 12 6s7 2 9.2 6c-2.2 4-5.4 6-9.2 6s-7-2-9.2-6zM12 9.3a2.7 2.7 0 1 1 0 5.4 2.7 2.7 0 0 1 0-5.4z",
  certo: "M5 12.8l4.5 4.5L19.5 7",
  fechar: "M6 6l12 12M18 6 6 18",
  hoje: "M3.5 4.5h7v6.5h-7zM13.5 4.5h7v6.5h-7zM3.5 14h7v5.5h-7zM13.5 14h7v5.5h-7z",
  alertas: "M6 17V11a6 6 0 0 1 12 0v6l1.5 1.5h-15zM10 21h4",
  desafio: "M12 3.5c4 0 6.8 5 6.8 9.5a6.8 6.8 0 0 1-13.6 0c0-4.5 2.8-9.5 6.8-9.5zM12.8 7.5 10 12.8h4L11.2 18",
  numeros: "M4 20V4M4 20h16.5M8 16.5v-4M12.5 16.5V8M17 16.5v-6",
  copiloto: "M4 5.5h16v10.5h-8.5L7 19.8V16H4zM8 9.5h8M8 12.5h5",
  tocar: "M7.5 5v14L19 12z",
  pausar: "M8.5 5.5v13M15.5 5.5v13",
  adiante: "M6 5.5v13L15 12zM18.5 5.5v13",
  tema: "M12 4a8 8 0 1 0 0 16zM12 4a8 8 0 0 1 0 16",
  pessoa: "M12 4.5a3.7 3.7 0 1 1 0 7.4 3.7 3.7 0 0 1 0-7.4zM4.8 20c.6-3.6 3.4-5.5 7.2-5.5s6.6 1.9 7.2 5.5",
  antes: "M14.5 5.5 8 12l6.5 6.5",
  depois: "M9.5 5.5 16 12l-6.5 6.5",
  ferramenta: "M5 6.5h14M5 12h14M5 17.5h8",
  enviar: "M4 12 20 4.5 16 20l-4.5-6zM11.5 14 20 4.5",
};

export function icone(nome, { classe = "icone", titulo } = {}) {
  return svg("svg", { class: classe, viewBox: "0 0 24 24", "aria-hidden": titulo ? null : "true", role: titulo ? "img" : null, "aria-label": titulo ?? null }, svg("path", { d: TRACOS[nome] ?? TRACOS.alerta }));
}
