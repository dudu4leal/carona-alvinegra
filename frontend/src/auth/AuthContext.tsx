import { createContext, useCallback, useContext, useMemo, useState } from 'react';
import type { ReactNode } from 'react';
import { api, clearToken, getPerfil, getToken, getUsuarioId, salvarSessao } from '../api/client';
import { sincronizarFila } from '../pwa/filaCheckins';
import type { LoginResponse, Perfil } from '../types';

interface AuthContextValue {
  token: string | null;
  perfil: Perfil | null;
  usuarioId: string | null;
  login: (email: string, senha: string) => Promise<Perfil>;
  logout: () => void;
}

const AuthContext = createContext<AuthContextValue | undefined>(undefined);

export function AuthProvider({ children }: { children: ReactNode }) {
  const [token, setTokenState] = useState<string | null>(() => {
    if (getToken() && !getPerfil()) {
      clearToken();
      return null;
    }

    return getToken();
  });
  const [perfil, setPerfil] = useState<Perfil | null>(() => getPerfil() as Perfil | null);
  const [usuarioId, setUsuarioId] = useState<string | null>(() => getUsuarioId());

  const login = useCallback(async (email: string, senha: string) => {
    const { data } = await api.post<LoginResponse>('/api/auth/login', {
      email,
      password: senha,
    });

    salvarSessao(data.token, data.perfil, data.usuarioId);
    setTokenState(data.token);
    setPerfil(data.perfil);
    setUsuarioId(data.usuarioId);
    void sincronizarFila();
    return data.perfil;
  }, []);

  const logout = useCallback(() => {
    clearToken();
    setTokenState(null);
    setPerfil(null);
    setUsuarioId(null);
  }, []);

  const value = useMemo(
    () => ({ token, perfil, usuarioId, login, logout }),
    [token, perfil, usuarioId, login, logout],
  );

  return <AuthContext.Provider value={value}>{children}</AuthContext.Provider>;
}

export function useAuth(): AuthContextValue {
  const context = useContext(AuthContext);

  if (!context) {
    throw new Error('useAuth deve ser usado dentro de AuthProvider.');
  }

  return context;
}
