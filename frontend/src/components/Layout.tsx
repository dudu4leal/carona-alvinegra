import { NavLink, Outlet, useNavigate } from 'react-router-dom';
import { useAuth } from '../auth/AuthContext';
import Icone from './Icone';
import type { NomeIcone } from './Icone';

const NAVEGACAO: { para: string; label: string; icone: NomeIcone }[] = [
  { para: '/grupos', label: 'Grupos', icone: 'grupos' },
  { para: '/participantes', label: 'Participantes', icone: 'participantes' },
  { para: '/jogos', label: 'Jogos', icone: 'jogos' },
  { para: '/pagamentos', label: 'Pagamentos', icone: 'pagamentos' },
  { para: '/alocacao', label: 'Alocação', icone: 'alocacao' },
  { para: '/lista', label: 'Lista oficial', icone: 'lista' },
  { para: '/dia-do-jogo', label: 'Dia do jogo', icone: 'embarque' },
  { para: '/adversarios', label: 'Adversários', icone: 'adversarios' },
  { para: '/competicoes', label: 'Competições', icone: 'competicoes' },
];

export default function Layout() {
  const { logout } = useAuth();
  const navigate = useNavigate();

  function sair() {
    logout();
    navigate('/login', { replace: true });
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

        <nav>
          {NAVEGACAO.map((item) => (
            <NavLink key={item.para} to={item.para} className={linkClass}>
              <Icone nome={item.icone} tamanho={16} />
              {item.label}
            </NavLink>
          ))}
        </nav>

        <button type="button" onClick={sair}>
          <Icone nome="sair" tamanho={15} />
          Sair
        </button>
      </header>

      <main className="conteudo">
        <Outlet />
      </main>
    </div>
  );
}
