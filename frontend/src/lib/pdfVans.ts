import { gerarPdfVans } from '../api/client';

export async function baixarPdfVans(jogoId: string): Promise<void> {
  const { arquivo, nome } = await gerarPdfVans(jogoId);
  const url = URL.createObjectURL(arquivo);
  const link = document.createElement('a');

  link.href = url;
  link.download = nome;
  document.body.appendChild(link);
  link.click();
  link.remove();
  window.setTimeout(() => URL.revokeObjectURL(url), 0);
}
