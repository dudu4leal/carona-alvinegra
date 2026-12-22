import { useRef, useState } from 'react';
import { NavLink, Outlet, useLocation, useNavigate } from 'react-router-dom';
import { useAuth } from '../auth/AuthContext';
import { CADASTROS, NAVEGACAO_PRINCIPAL } from '../lib/navegacao';
import BarraInferior from './BarraInferior';
import FolhaMais from './FolhaMais';
import Icone from './Icone';

const ROTAS_CADASTRO = CADASTROS.map((item) => item.para);

export default function Layout() {
  const { logout, perfil } = useAuth();
  const navigate = useNavigate();
  const location = useLocation();
  const [maisAberto, setMaisAberto] = useState(false);
  const refMais = useRef<HTMLButtonElement>(null);
  const detailsRef = useRef<HTMLDetailsElement>(null);

  const ehResponsavel = perfil === 'Responsavel';
  const cadastroAtivo = ROTAS_CADASTRO.includes(location.pathname);

  function sair() {
    logout();
    navigate('/login', { replace: true });
  }

  function fecharMais() {
    setMaisAberto(false);
    refMais.current?.focus();
  }

  function fecharMenuCadastros() {
    detailsRef.current?.removeAttribute('open');
  }

  const linkClass = ({ isActive }: { isActive: boolean }) =>
    isActive ? 'ativo' : undefined;

  return (
    <div className="app">
      <header className="topo">
        <span className="marca">
          <span className="marca-icone">
            <Icone nome="estrela" tamanho={17} />
          </span>
          <span>
            Carona Alvinegra
            <small>Petrópolis</small>
          </span>
        </span>

        {!ehResponsavel && (
          <nav>
            {NAVEGACAO_PRINCIPAL.map((item) => (
              <NavLink key={item.para} to={item.para} className={linkClass}>
                <Icone nome={item.icone} tamanho={16} />
                {item.label}
              </NavLink>
            ))}

            <details className="menu-cadastros" ref={detailsRef}>
              <summary className={cadastroAtivo ? 'ativo' : undefined}>Cadastros</summary>
              <div className="menu-cadastros-itens">
                {CADASTROS.map((item) => (
                  <NavLink
                    key={item.para}
                    to={item.para}
                    className={linkClass}
                    onClick={fecharMenuCadastros}
                  >
                    <Icone nome={item.icone} tamanho={16} />
                    {item.label}
                  </NavLink>
                ))}
              </div>
            </details>
          </nav>
        )}

        <button type="button" onClick={sair}>
          <Icone nome="sair" tamanho={15} />
          Sair
        </button>
      </header>

      <main className="conteudo">
        <Outlet />
      </main>

      {!ehResponsavel && (
        <>
          <BarraInferior
            aberta={maisAberto}
            onAbrirMais={() => setMaisAberto(true)}
            refMais={refMais}
          />
          <FolhaMais aberta={maisAberto} onFechar={fecharMais} />
        </>
      )}
    </div>
  );
}
