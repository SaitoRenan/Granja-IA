// Roda antes de a página aparecer, para o tema escolhido não piscar. Por isso não é um módulo.
try {
  const tema = localStorage.getItem("granja-ia.tema");
  if (tema) document.documentElement.dataset.tema = tema;
} catch { /* sem armazenamento, vale o tema do sistema */ }
