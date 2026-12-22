import type { ReactNode } from 'react';
import { Navigate, Route, Routes } from 'react-router-dom';
import { useAuth } from './auth/AuthContext';
import Layout from './components/Layout';
import LoginPage from './pages/LoginPage';
import InicioPage from './pages/InicioPage';
import GruposPage from './pages/GruposPage';
import GrupoFormPage from './pages/GrupoFormPage';
import ParticipantesPage from './pages/ParticipantesPage';
import ParticipanteFormPage from './pages/ParticipanteFormPage';
import JogosPage from './pages/JogosPage';
import JogoFormPage from './pages/JogoFormPage';
import JogoParticipantesPage from './pages/JogoParticipantesPage';
import JogoVansPage from './pages/JogoVansPage';
import PagamentosPage from './pages/PagamentosPage';
import AlocacaoPage from './pages/AlocacaoPage';
import ListaPage from './pages/ListaPage';
import DiaDoJogoPage from './pages/DiaDoJogoPage';
import AdversariosPage from './pages/AdversariosPage';
import CompeticoesPage from './pages/CompeticoesPage';
import AdversarioFormPage from './pages/AdversarioFormPage';
import CompeticaoFormPage from './pages/CompeticaoFormPage';
import EstadiosPage from './pages/EstadiosPage';
import EstadioFormPage from './pages/EstadioFormPage';
import PremiacaoPage from './pages/PremiacaoPage';
import UsuariosPage from './pages/UsuariosPage';
import FinancasPage from './pages/FinancasPage';
import JogoFinancasPage from './pages/JogoFinancasPage';

function ProtectedRoute({ children }: { children: ReactNode }) {
  const { token } = useAuth();

  return token ? <>{children}</> : <Navigate to="/login" replace />;
}

export default function App() {
  const { perfil } = useAuth();

  if (perfil === 'Responsavel') {
    return (
      <Routes>
        <Route path="/login" element={<LoginPage />} />

        <Route
          element={
            <ProtectedRoute>
              <Layout />
            </ProtectedRoute>
          }
        >
          <Route path="/dia-do-jogo" element={<DiaDoJogoPage />} />
          <Route path="*" element={<Navigate to="/dia-do-jogo" replace />} />
        </Route>
      </Routes>
    );
  }

  return (
    <Routes>
      <Route path="/login" element={<LoginPage />} />

      <Route
        element={
          <ProtectedRoute>
            <Layout />
          </ProtectedRoute>
        }
      >
        <Route path="/" element={<Navigate to="/inicio" replace />} />
        <Route path="/inicio" element={<InicioPage />} />
        <Route path="/grupos" element={<GruposPage />} />
        <Route path="/grupos/:id" element={<GrupoFormPage />} />
        <Route path="/participantes" element={<ParticipantesPage />} />
        <Route path="/participantes/:id" element={<ParticipanteFormPage />} />
        <Route path="/jogos" element={<JogosPage />} />
        <Route path="/jogos/:id" element={<JogoFormPage />} />
        <Route path="/jogos/:id/participantes" element={<JogoParticipantesPage />} />
        <Route path="/jogos/:id/vans" element={<JogoVansPage />} />
        <Route path="/jogos/:id/financas" element={<JogoFinancasPage />} />
        <Route path="/pagamentos" element={<PagamentosPage />} />
        <Route path="/alocacao" element={<AlocacaoPage />} />
        <Route path="/lista" element={<ListaPage />} />
        <Route path="/dia-do-jogo" element={<DiaDoJogoPage />} />
        <Route path="/adversarios" element={<AdversariosPage />} />
        <Route path="/adversarios/:id" element={<AdversarioFormPage />} />
        <Route path="/competicoes" element={<CompeticoesPage />} />
        <Route path="/competicoes/:id" element={<CompeticaoFormPage />} />
        <Route path="/estadios" element={<EstadiosPage />} />
        <Route path="/estadios/:id" element={<EstadioFormPage />} />
        <Route path="/premiacao" element={<PremiacaoPage />} />
        <Route path="/financas" element={<FinancasPage />} />
        <Route path="/usuarios" element={<UsuariosPage />} />
        <Route path="/cadastros/*" element={<Navigate to="/adversarios" replace />} />
      </Route>

      <Route path="*" element={<Navigate to="/" replace />} />
    </Routes>
  );
}
