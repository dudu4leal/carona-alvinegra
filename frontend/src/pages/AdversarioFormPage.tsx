import { useEffect, useState } from 'react';
import type { ChangeEvent, FormEvent } from 'react';
import { useNavigate, useParams } from 'react-router-dom';
import axios from 'axios';
import { api, apiErrorMessage } from '../api/client';
import { iniciais } from '../lib/iniciais';
import type { Adversario, AdversarioRequest } from '../types';

const TIPOS_LOGO = ['image/png', 'image/jpeg', 'image/webp'];
const TAMANHO_MAXIMO_LOGO = 512 * 1024;

function lerComoDataUrl(arquivo: File): Promise<string> {
  return new Promise((resolve, reject) => {
    const leitor = new FileReader();
    leitor.onload = () => resolve(String(leitor.result));
    leitor.onerror = () => reject(new Error('Falha ao ler o arquivo.'));
    leitor.readAsDataURL(arquivo);
  });
}

export default function AdversarioFormPage() {
  const { id } = useParams<{ id: string }>();
  const navigate = useNavigate();
  const [nome, setNome] = useState('');
  const [logoAtual, setLogoAtual] = useState<string | null>(null);
  const [logoSelecionada, setLogoSelecionada] = useState<string | null>(null);
  const [removerLogo, setRemoverLogo] = useState(false);
  const [erro, setErro] = useState('');
  const [carregando, setCarregando] = useState(true);
  const [naoEncontrado, setNaoEncontrado] = useState(false);

  useEffect(() => {
    if (!id) {
      setNaoEncontrado(true);
      setCarregando(false);
      return;
    }

    let ativo = true;

    void (async () => {
      try {
        const { data } = await api.get<Adversario>(`/api/adversarios/${id}`);

        if (!ativo) {
          return;
        }

        setNome(data.nome);
        setLogoAtual(data.logo);
      } catch (error) {
        if (!ativo) {
          return;
        }

        if (axios.isAxiosError(error) && error.response?.status === 404) {
          setNaoEncontrado(true);
        } else {
          setErro(apiErrorMessage(error));
        }
      } finally {
        if (ativo) {
          setCarregando(false);
        }
      }
    })();

    return () => {
      ativo = false;
    };
  }, [id]);

  async function escolherLogo(event: ChangeEvent<HTMLInputElement>) {
    const arquivo = event.target.files?.[0];

    if (!arquivo) {
      return;
    }

    if (!TIPOS_LOGO.includes(arquivo.type)) {
      setErro('Tipo de logo não permitido. Use PNG, JPEG ou WebP.');
      return;
    }

    if (arquivo.size > TAMANHO_MAXIMO_LOGO) {
      setErro('A logo deve ter no máximo 512 KB.');
      return;
    }

    try {
      const dataUrl = await lerComoDataUrl(arquivo);
      setLogoSelecionada(dataUrl);
      setRemoverLogo(false);
      setErro('');
    } catch {
      setErro('Não foi possível ler a imagem.');
    }
  }

  function descartarLogo() {
    setRemoverLogo(true);
    setLogoSelecionada(null);
    setErro('');
  }

  async function salvar(event: FormEvent) {
    event.preventDefault();

    if (!id) {
      return;
    }

    const payload: AdversarioRequest = { nome };

    try {
      await api.put(`/api/adversarios/${id}`, payload);

      if (logoSelecionada) {
        await api.put(`/api/adversarios/${id}/logo`, { logo: logoSelecionada });
      } else if (removerLogo) {
        await api.delete(`/api/adversarios/${id}/logo`);
      }

      navigate('/adversarios');
    } catch (error) {
      setErro(apiErrorMessage(error));
    }
  }

  if (naoEncontrado) {
    return (
      <section>
        <h1>Editar adversário</h1>
        <p className="erro">Registro não encontrado.</p>
        <button type="button" onClick={() => navigate('/adversarios')}>
          Voltar
        </button>
      </section>
    );
  }

  const logoPreview = removerLogo ? null : (logoSelecionada ?? logoAtual);

  return (
    <section>
      <h1>Editar adversário</h1>

      {erro && <p className="erro">{erro}</p>}

      {!carregando && (
        <div className="logo-preview">
          <span className="medalhao grande" aria-hidden="true">
            {logoPreview ? <img src={logoPreview} alt="" /> : iniciais(nome || '?')}
          </span>

          {logoPreview && (
            <button type="button" onClick={descartarLogo}>
              Remover logo
            </button>
          )}
        </div>
      )}

      {carregando ? (
        <p className="carregando">Carregando…</p>
      ) : (
        <form onSubmit={(event) => void salvar(event)} className="formulario">
          <label>
            Nome
            <input value={nome} onChange={(event) => setNome(event.target.value)} required />
          </label>

          <label>
            Logo
            <input
              type="file"
              accept="image/png,image/jpeg,image/webp"
              onChange={(event) => {
                void escolherLogo(event);
                event.target.value = '';
              }}
            />
          </label>

          <div className="acoes">
            <button type="submit">Salvar</button>
            <button type="button" onClick={() => navigate('/adversarios')}>
              Cancelar
            </button>
          </div>
        </form>
      )}
    </section>
  );
}
