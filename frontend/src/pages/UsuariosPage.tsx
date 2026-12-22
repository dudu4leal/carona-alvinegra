import { useCallback, useEffect, useMemo, useRef, useState } from 'react';
import type { FormEvent } from 'react';
import {
  api,
  apiErrorMessage,
  criarUsuario,
  excluirUsuario,
  listarUsuarios,
} from '../api/client';
import { useAuth } from '../auth/AuthContext';
import CabecalhoPagina from '../components/CabecalhoPagina';
import CampoBusca from '../components/CampoBusca';
import TabelaRolavel from '../components/TabelaRolavel';
import { useBusca } from '../hooks/useBusca';
import type { Participante, Perfil, Usuario } from '../types';

const LIMITE_VISIVEIS = 40;
const textosDoParticipante = (p: Participante) => [p.nome];

function rotuloPerfil(perfil: Perfil): string {
  return perfil === 'Admin' ? 'Administrador' : 'Responsável';
}

export default function UsuariosPage() {
  const { usuarioId } = useAuth();
  const [usuarios, setUsuarios] = useState<Usuario[]>([]);
  const [participantes, setParticipantes] = useState<Participante[]>([]);
  const [carregando, setCarregando] = useState(true);
  const [erro, setErro] = useState('');
  const [enviando, setEnviando] = useState(false);
  const [perfil, setPerfil] = useState<Perfil>('Admin');
  const [email, setEmail] = useState('');
  const [senha, setSenha] = useState('');
  const [busca, setBusca] = useState('');
  const [participanteId, setParticipanteId] = useState<string | null>(null);
  const [modalAberto, setModalAberto] = useState(false);
  const refBotaoSeletor = useRef<HTMLButtonElement>(null);

  const carregar = useCallback(async () => {
    setCarregando(true);

    try {
      const [lista, todos] = await Promise.all([
        listarUsuarios(),
        api.get<Participante[]>('/api/participantes').then((r) => r.data),
      ]);
      setUsuarios(lista);
      setParticipantes(
        [...todos].sort((a, b) => a.nome.localeCompare(b.nome, 'pt-BR', { sensitivity: 'base' })),
      );
      setErro('');
    } catch (error) {
      setErro(apiErrorMessage(error));
    } finally {
      setCarregando(false);
    }
  }, []);

  useEffect(() => {
    void carregar();
  }, [carregar]);

  const visiveis = useBusca(participantes, busca, textosDoParticipante);
  const selecionado = useMemo(
    () => participantes.find((p) => p.id === participanteId) ?? null,
    [participantes, participanteId],
  );

  const abrirSeletor = useCallback(() => {
    setBusca('');
    setModalAberto(true);
  }, []);

  const fecharSeletor = useCallback(() => {
    setModalAberto(false);
    refBotaoSeletor.current?.focus();
  }, []);

  useEffect(() => {
    if (!modalAberto) {
      return;
    }

    function aoTeclar(event: KeyboardEvent) {
      if (event.key === 'Escape') {
        fecharSeletor();
      }
    }

    window.addEventListener('keydown', aoTeclar);

    return () => window.removeEventListener('keydown', aoTeclar);
  }, [modalAberto, fecharSeletor]);

  function escolher(id: string) {
    setParticipanteId(id);
    fecharSeletor();
  }

  async function criar(event: FormEvent) {
    event.preventDefault();
    setEnviando(true);
    setErro('');

    try {
      await criarUsuario({
        email,
        senha,
        perfil,
        participanteId: perfil === 'Responsavel' ? participanteId : null,
      });
      setEmail('');
      setSenha('');
      setBusca('');
      setParticipanteId(null);
      await carregar();
    } catch (error) {
      setErro(apiErrorMessage(error));
    } finally {
      setEnviando(false);
    }
  }

  async function excluir(usuario: Usuario) {
    if (!window.confirm(`Excluir o acesso de "${usuario.email}"?`)) {
      return;
    }

    try {
      await excluirUsuario(usuario.id);
      await carregar();
    } catch (error) {
      setErro(apiErrorMessage(error));
    }
  }

  return (
    <>
      <CabecalhoPagina titulo="Acessos" subtitulo="Administradores e responsáveis de van." />
      {erro && <p className="erro">{erro}</p>}

      <form className="cartao formulario" onSubmit={(e) => void criar(e)}>
        <h2>Novo acesso</h2>
        <label>
          Perfil
          <select value={perfil} onChange={(e) => setPerfil(e.target.value as Perfil)}>
            <option value="Admin">Administrador</option>
            <option value="Responsavel">Responsável</option>
          </select>
        </label>
        <label>
          E-mail
          <input
            type="email"
            value={email}
            onChange={(e) => setEmail(e.target.value)}
            autoComplete="off"
            required
          />
        </label>
        <label>
          Senha
          <input
            type="password"
            value={senha}
            onChange={(e) => setSenha(e.target.value)}
            autoComplete="new-password"
            minLength={6}
            required
          />
        </label>

        {perfil === 'Responsavel' && (
          <div className="campo-seletor">
            <span className="campo-seletor-rotulo">Participante responsável</span>
            <div className="seletor-linha">
              <span className={selecionado ? 'seletor-nome' : 'seletor-nome vazio-nome'}>
                {selecionado ? selecionado.nome : 'Nenhum participante selecionado'}
              </span>
              {selecionado && <span className="selo selo-rota">{selecionado.rota}</span>}
              <button type="button" ref={refBotaoSeletor} onClick={abrirSeletor}>
                {selecionado ? 'Trocar' : 'Escolher'}
              </button>
            </div>
            <p className="vazio">
              O responsável vê apenas a van em que este participante é o responsável.
            </p>
          </div>
        )}

        <button type="submit" disabled={enviando || (perfil === 'Responsavel' && !participanteId)}>
          {enviando ? 'Criando…' : 'Criar acesso'}
        </button>
      </form>

      {modalAberto && (
        <>
          <button
            type="button"
            className="modal-fundo"
            aria-label="Fechar escolha de participante"
            onClick={fecharSeletor}
          />

          <div className="modal" role="dialog" aria-modal="true" aria-label="Escolher participante">
            <div className="modal-topo">
              <h2>Escolher participante</h2>
              <button type="button" onClick={fecharSeletor}>
                Fechar
              </button>
            </div>

            <CampoBusca
              valor={busca}
              onChange={setBusca}
              placeholder="Pesquisar por nome"
              autoFocus
            />

            {visiveis.length === 0 ? (
              <p className="vazio">Nenhum participante encontrado.</p>
            ) : (
              <ul className="escolher-lista">
                {visiveis.slice(0, LIMITE_VISIVEIS).map((p) => (
                  <li key={p.id}>
                    <button
                      type="button"
                      className={p.id === participanteId ? 'ativo' : undefined}
                      onClick={() => escolher(p.id)}
                    >
                      <span className="seletor-nome">{p.nome}</span>
                      <span className="selo selo-rota">{p.rota}</span>
                    </button>
                  </li>
                ))}
              </ul>
            )}

            {visiveis.length > LIMITE_VISIVEIS && (
              <p className="vazio">
                Mostrando {LIMITE_VISIVEIS} de {visiveis.length}. Refine a busca para ver outros.
              </p>
            )}

            <div className="acoes">
              <button type="button" onClick={fecharSeletor}>
                Fechar
              </button>
            </div>
          </div>
        </>
      )}

      {carregando ? (
        <p className="carregando">Carregando…</p>
      ) : usuarios.length === 0 ? (
        <p className="vazio">Nenhum acesso cadastrado.</p>
      ) : (
        <TabelaRolavel>
          <thead>
            <tr>
              <th>Perfil</th>
              <th>E-mail</th>
              <th>Participante</th>
              <th>Ações</th>
            </tr>
          </thead>
          <tbody>
            {usuarios.map((usuario) => (
              <tr key={usuario.id}>
                <td data-label="Perfil">{rotuloPerfil(usuario.perfil)}</td>
                <td data-label="E-mail">{usuario.email}</td>
                <td data-label="Participante">{usuario.participanteNome ?? '—'}</td>
                <td data-label="Ações">
                  <button
                    type="button"
                    className="perigo"
                    disabled={usuario.id === usuarioId}
                    onClick={() => void excluir(usuario)}
                  >
                    Excluir
                  </button>
                </td>
              </tr>
            ))}
          </tbody>
        </TabelaRolavel>
      )}
    </>
  );
}
