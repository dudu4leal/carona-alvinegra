# Spec 250: Logo do adversário e remoção da contagem visível de uso — Design

## Design Approach

A logo é armazenada no próprio PostgreSQL (`bytea` + content type) e trafega embutida em `AdversarioResponse` como **data URL** (`data:image/png;base64,...`). Assim o `<img src={adversario.logo}>` funciona sem endpoint binário (que não receberia o JWT do header) e sem volume novo no Docker. O upload é feito no **formulário de edição do time** (`PUT /api/adversarios/{id}/logo`) e a remoção em `DELETE /api/adversarios/{id}/logo`.

A contagem de uso ("usado em N jogos") sai das telas: as listas deixam de chamar `GET /api/jogos`; o servidor continua impedindo exclusão de registro usado por jogo (`409`).

## Architecture Decisions

- **Data URL em `AdversarioResponse.Logo` (KISS):** evita endpoint binário, `Blob`/`URL.createObjectURL`, exceções de autenticação ou cache separado; o payload é limitado a 512 KB por logo e o catálogo é pequeno (dezenas de times).
- **Validação no domínio/serviço com mensagens exatas (ADR-001):** `Adversario.DefinirLogo` só guarda bytes + content type; a interpretação/validação do data URL fica em `AdversarioService.InterpretarLogo` (Application), que lança `DomainException` (`400` via `DomainExceptionMiddleware`).
- **Migração aditiva:** duas colunas nullable em `Adversarios` — nenhum dado existente é alterado.
- **Frontend valida antes de ler o arquivo:** tipo e tamanho (512 KB) são checados com as mesmas mensagens do servidor, evitando uploads inúteis.
- **`iniciais()` em `frontend/src/lib/iniciais.ts`:** usado pela ficha (`AdversariosPage`) e pelo preview do formulário (`AdversarioFormPage`) — um só lugar.
- **Sem otimização de imagem no cliente (KISS):** o arquivo é enviado como está (o limite de 512 KB é a proteção).

## Component: `Adversario` (Domain)

**File:** `backend/src/CaronaAlvinegra.Domain/Entities/Adversario.cs`

Acrescentar, junto às propriedades existentes:

```csharp
    public byte[]? Logo { get; private set; }
    public string? LogoContentType { get; private set; }
```

E os métodos:

```csharp
    public void DefinirLogo(byte[] logo, string contentType)
    {
        Logo = logo;
        LogoContentType = contentType;
    }

    public void RemoverLogo()
    {
        Logo = null;
        LogoContentType = null;
    }
```

## Component: `AdversarioConfiguration`

**File:** `backend/src/CaronaAlvinegra.Infrastructure/Data/Configurations/AdversarioConfiguration.cs`

Depois de `builder.HasIndex(a => a.Nome).IsUnique();`:

```csharp
        builder.Property(a => a.LogoContentType).HasMaxLength(100);
```

(`Logo` é `byte[]?` → `bytea` nullable por convenção; não precisa de configuração.)

**Migração:** gerar com o workaround do L1:

```bash
env 'PROGRAMFILES(X86)=C:\Program Files (x86)' 'PROGRAMFILES=C:\Program Files' \
    'PROGRAMDATA=C:\ProgramData' "APPDATA=$HOME/AppData/Roaming" \
    "LOCALAPPDATA=$HOME/AppData/Local" MSBUILDDISABLENODEREUSE=1 \
    dotnet ef migrations add AddAdversarioLogo \
      --project backend/src/CaronaAlvinegra.Infrastructure \
      --startup-project backend/src/CaronaAlvinegra.Api
```

`Up` esperado: `AddColumn<byte[]>("Logo", "Adversarios", type: "bytea", nullable: true)` e `AddColumn<string>("LogoContentType", "Adversarios", type: "character varying(100)", maxLength: 100, nullable: true)`. `Down`: `DropColumn` das duas.

## Component: DTOs

**File:** `backend/src/CaronaAlvinegra.Application/Dtos/AdversarioDtos.cs` (substituir)

```csharp
namespace CaronaAlvinegra.Application.Dtos;

public record AdversarioRequest(string Nome);
public record AdversarioLogoRequest(string Logo);
public record AdversarioResponse(Guid Id, string Nome, string? Logo);
```

## Component: `AdversarioService`

**File:** `backend/src/CaronaAlvinegra.Application/Services/AdversarioService.cs`

Acrescentar os membros:

```csharp
    private const int TamanhoMaximoLogoBytes = 512 * 1024;

    private static readonly string[] TiposDeLogoPermitidos =
    {
        "image/png", "image/jpeg", "image/webp"
    };
```

```csharp
    public async Task<AdversarioResponse?> DefinirLogoAsync(Guid id, AdversarioLogoRequest request)
    {
        var adversario = await _adversarios.GetByIdAsync(id);

        if (adversario is null)
            return null;

        var (bytes, contentType) = InterpretarLogo(request.Logo);

        adversario.DefinirLogo(bytes, contentType);
        _adversarios.Update(adversario);
        await _adversarios.SaveChangesAsync();

        return ParaResponse(adversario);
    }

    public async Task<AdversarioResponse?> RemoverLogoAsync(Guid id)
    {
        var adversario = await _adversarios.GetByIdAsync(id);

        if (adversario is null)
            return null;

        adversario.RemoverLogo();
        _adversarios.Update(adversario);
        await _adversarios.SaveChangesAsync();

        return ParaResponse(adversario);
    }

    private static (byte[] Bytes, string ContentType) InterpretarLogo(string? dataUrl)
    {
        const string marcador = ";base64,";
        const string formatoInvalido = "Logo inválida. Envie a imagem em data URL base64.";

        var bruto = dataUrl ?? string.Empty;
        var posicao = bruto.IndexOf(marcador, StringComparison.Ordinal);

        if (!bruto.StartsWith("data:", StringComparison.Ordinal) || posicao < 0)
            throw new DomainException(formatoInvalido);

        var contentType = bruto[5..posicao];

        if (!TiposDeLogoPermitidos.Contains(contentType))
            throw new DomainException("Tipo de logo não permitido. Use PNG, JPEG ou WebP.");

        byte[] bytes;

        try
        {
            bytes = Convert.FromBase64String(bruto[(posicao + marcador.Length)..]);
        }
        catch (FormatException)
        {
            throw new DomainException(formatoInvalido);
        }

        if (bytes.Length == 0)
            throw new DomainException(formatoInvalido);

        if (bytes.Length > TamanhoMaximoLogoBytes)
            throw new DomainException("A logo deve ter no máximo 512 KB.");

        return (bytes, contentType);
    }
```

`ParaResponse` passa a incluir a data URL:

```csharp
    private static AdversarioResponse ParaResponse(Adversario adversario) =>
        new(
            adversario.Id,
            adversario.Nome,
            adversario.Logo is null || adversario.LogoContentType is null
                ? null
                : $"data:{adversario.LogoContentType};base64,{Convert.ToBase64String(adversario.Logo)}");
```

**Ordem das validações (determinística):** formato (`data:` + `;base64,`) → tipo permitido → base64 válido/não vazio → tamanho máximo.

## Component: `AdversariosController`

**File:** `backend/src/CaronaAlvinegra.Api/Controllers/AdversariosController.cs`

Acrescentar:

```csharp
    [HttpPut("{id:guid}/logo")]
    public async Task<ActionResult<AdversarioResponse>> DefinirLogo(Guid id, AdversarioLogoRequest request)
    {
        var adversario = await _service.DefinirLogoAsync(id, request);
        return adversario is null ? NotFound() : Ok(adversario);
    }

    [HttpDelete("{id:guid}/logo")]
    public async Task<ActionResult<AdversarioResponse>> RemoverLogo(Guid id)
    {
        var adversario = await _service.RemoverLogoAsync(id);
        return adversario is null ? NotFound() : Ok(adversario);
    }
```

## Frontend

### `frontend/src/types/index.ts`

```ts
export interface Adversario {
  id: string;
  nome: string;
  logo: string | null;
}
```

### `frontend/src/lib/iniciais.ts` (novo)

```ts
export function iniciais(nome: string): string {
  const partes = nome.trim().split(/\s+/).filter(Boolean);

  if (partes.length === 0) {
    return '?';
  }

  if (partes.length === 1) {
    return partes[0].slice(0, 2).toUpperCase();
  }

  return (partes[0][0] + partes[1][1 - 1]).toUpperCase();
}
```

> Implementação final usa `partes[0][0] + partes[1][0]` (a mesma lógica que estava em `AdversariosPage.tsx`).

### `frontend/src/pages/AdversariosPage.tsx`

- Remover `import type { Jogo }` e o estado `jogos`; `carregar` passa a chamar só `api.get<Adversario[]>('/api/adversarios')`.
- Remover `textoUso` e a `<span className="ficha-uso">`.
- Importar `iniciais` de `../lib/iniciais`.
- Medalhão:

```tsx
<span className="medalhao" aria-hidden="true">
  {adversario.logo ? <img src={adversario.logo} alt="" /> : iniciais(adversario.nome)}
</span>
```

- `.ficha-rodape` fica com apenas:

```tsx
<div className="ficha-rodape">
  <div className="acoes compactas">
    <button type="button" onClick={() => navigate(`/adversarios/${adversario.id}`)}>
      Editar
    </button>
    <button type="button" className="perigo" onClick={() => void excluir(adversario)}>
      Excluir
    </button>
  </div>
</div>
```

### `frontend/src/pages/CompeticoesPage.tsx`

- Remover `import type { Jogo }`, o estado `jogos`, o `Promise.all` (carrega só `GET /api/competicoes`), `textoUso` e a `<span className="ficha-uso">`.
- `.ficha-rodape` fica só com as ações (mesmo bloco acima).

### `frontend/src/pages/AdversarioFormPage.tsx`

Estados novos:

```tsx
const [logoAtual, setLogoAtual] = useState<string | null>(null);
const [logoSelecionada, setLogoSelecionada] = useState<string | null>(null);
const [removerLogo, setRemoverLogo] = useState(false);
```

Constantes no topo do arquivo:

```tsx
const TIPOS_LOGO = ['image/png', 'image/jpeg', 'image/webp'];
const TAMANHO_MAXIMO_LOGO = 512 * 1024;
```

No efeito de carga, guardar o logo atual:

```tsx
setNome(data.nome);
setLogoAtual(data.logo);
```

Preview (entre `{erro && ...}` e o `<form>`, apenas quando `!carregando`):

```tsx
const logoPreview = removerLogo ? null : (logoSelecionada ?? logoAtual);
```

```tsx
{!carregando && (
  <div className="logo-preview">
    <span className="medalhao grande" aria-hidden="true">
      {logoPreview ? <img src={logoPreview} alt="" /> : iniciais(nome || '?')}
    </span>

    {logoPreview && (
      <button type="button" onClick={() => { setRemoverLogo(true); setLogoSelecionada(null); setErro(''); }}>
        Remover logo
      </button>
    )}
  </div>
)}
```

Handlers:

```tsx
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

function lerComoDataUrl(arquivo: File): Promise<string> {
  return new Promise((resolve, reject) => {
    const leitor = new FileReader();
    leitor.onload = () => resolve(String(leitor.result));
    leitor.onerror = () => reject(new Error('Falha ao ler o arquivo.'));
    leitor.readAsDataURL(arquivo);
  });
}
```

No input de arquivo: `onChange={(event) => { void escolherLogo(event); event.target.value = ''; }}`.

`salvar`:

```tsx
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
```

No formulário, entre o label `Nome` e o `div.acoes`:

```tsx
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
```

### CSS — `frontend/src/index.css` (seção `/* ---------- Fichas de cadastro ---------- */`)

- `.medalhao`: acrescentar `overflow: hidden;`.
- Nova regra:

```css
.medalhao img {
  display: block;
  width: 100%;
  height: 100%;
  object-fit: cover;
}

.medalhao.grande {
  width: 64px;
  height: 64px;
  font-size: 1rem;
}

.logo-preview {
  display: flex;
  align-items: center;
  gap: 0.75rem;
  margin-bottom: 1rem;
}
```

- `.ficha-rodape`: trocar `justify-content: space-between;` por `justify-content: flex-end;`.
- Remover a regra `.ficha-uso`.

## Data Flow

1. **Upload:** `AdversarioFormPage` → escolhe arquivo → valida tipo/tamanho → `FileReader` → data URL no estado → preview → `Salvar` → `PUT /api/adversarios/{id}` (nome) → `PUT /api/adversarios/{id}/logo { logo }` → `AdversarioService` interpreta/valida → `Adversario.DefinirLogo(bytes, contentType)` → `Adversarios` → `AdversarioResponse` com data URL.
2. **Exibição:** `GET /api/adversarios` devolve `logo` (data URL ou `null`) → `AdversariosPage` renderiza `<img>` no medalhão ou `iniciais(nome)`.
3. **Remoção:** `Remover logo` no preview → `Salvar` → `DELETE /api/adversarios/{id}/logo` → `Adversario.RemoverLogo()` → resposta com `logo: null`.
4. **Exclusão bloqueada (inalterada):** `DELETE /api/adversarios/{id}` sem logo envolvida continua respondendo `409` quando há jogos (`ExistsByAdversarioAsync`).

## Data Structures

**`Adversarios` (alterada):**

| Coluna | Tipo | Nulo |
|---|---|---|
| `Logo` | `bytea` | sim |
| `LogoContentType` | `character varying(100)` | sim |

**`AdversarioResponse` (JSON camelCase):**

```json
{ "id": "guid", "nome": "Vasco", "logo": "data:image/png;base64,iVBORw0..." }
```

## File / Module Layout

**Novos:** `backend/src/CaronaAlvinegra.Infrastructure/Migrations/<ts>_AddAdversarioLogo.cs` (+ `.Designer.cs`), `frontend/src/lib/iniciais.ts`.
**Modificados:** `Adversario.cs`, `AdversarioConfiguration.cs`, `AdversarioDtos.cs`, `AdversarioService.cs`, `AdversariosController.cs`, `ApplicationDbContextModelSnapshot.cs` (gerado), `frontend/src/types/index.ts`, `frontend/src/pages/AdversariosPage.tsx`, `CompeticoesPage.tsx`, `AdversarioFormPage.tsx`, `frontend/src/index.css`; testes `AdversarioCompeticaoTests.cs`, `AdversarioServiceTests.cs`.
**Não modificados:** `Competicao*`, `Jogo*`, `client.ts`, `package.json`.

## Testing Strategy

| # | Arquivo | Teste | Espera |
|---|---|---|---|
| 1 | `AdversarioCompeticaoTests` | `Adversario_DefinirERemoverLogo` | `Logo`/`LogoContentType` definidos e depois `null` |
| 2 | `AdversarioServiceTests` | `DefinirLogoAsync_DefineLogo` | `response.Logo` começa com `data:image/png;base64,` |
| 3 | `AdversarioServiceTests` | `DefinirLogoAsync_Inexistente_RetornaNull` | `null` |
| 4 | `AdversarioServiceTests` | `DefinirLogoAsync_FormatoInvalido_LancaDomainException` | mensagem `Logo inválida` |
| 5 | `AdversarioServiceTests` | `DefinirLogoAsync_TipoNaoPermitido_LancaDomainException` | `data:image/gif;base64,...` → `Tipo de logo não permitido` |
| 6 | `AdversarioServiceTests` | `DefinirLogoAsync_MuitoGrande_LancaDomainException` | > 512 KB → `no máximo 512 KB` |
| 7 | `AdversarioServiceTests` | `RemoverLogoAsync_RemoveLogo` | `response.Logo == null` |
| 8 | `AdversarioServiceTests` | `RemoverLogoAsync_Inexistente_RetornaNull` | `null` |

PNG base64 válido usado nos testes: `iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mNk+A8AAQUBAScY42YAAAAASUVORK5CYII=`.

**Verificações de comando:** `dotnet build` (0 erros/avisos), `dotnet test` (0 falhas), `npx tsc --noEmit` (exit 0), `npm run build` (exit 0), `docker compose up -d --build` + `ps`, e smoke `curl`: `PUT .../logo` 200 com `logo` data URL, `GET /api/adversarios` com o campo, `DELETE .../logo` 200 com `logo: null`, tipo inválido 400.

## Migration / Rollback

- **Migração:** `AddAdversarioLogo` — aditiva, só colunas nullable; aplicada no startup do backend.
- **Rollback:** reverter o commit e `dotnet ef database update <migração-anterior>` (derruba as duas colunas); nenhum dado existente é afetado.
