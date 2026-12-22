/** Remove tudo que não é dígito e limita a 11 caracteres. */
export function somenteDigitos(valor: string): string {
  return valor.replace(/\D/g, '').slice(0, 11);
}

/** 52998224725 → 529.982.247-25; máscara parcial enquanto o usuário digita. */
export function formatarCpf(digitos: string): string {
  const d = digitos.replace(/\D/g, '').slice(0, 11);

  if (d.length <= 3) return d;
  if (d.length <= 6) return `${d.slice(0, 3)}.${d.slice(3)}`;
  if (d.length <= 9) return `${d.slice(0, 3)}.${d.slice(3, 6)}.${d.slice(6)}`;

  return `${d.slice(0, 3)}.${d.slice(3, 6)}.${d.slice(6, 9)}-${d.slice(9)}`;
}
