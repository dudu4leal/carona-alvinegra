# Lessons Learned

Registro de dificuldades reais encontradas durante a implementação e o padrão de solução reutilizável.

---

## L1: NuGet quebra no Windows quando variáveis de ambiente de diretórios estão ausentes

**Date:** 2026-10-19
**Category:** tooling

**Problem:** `dotnet restore`, `dotnet build` e `dotnet nuget list source` falhavam com `error : Value cannot be null. (Parameter 'path1')` no `_GetRestoreSettings` (NuGet.targets), em todos os projetos com `PackageReference`. A causa raiz: o Windows desta máquina não define `PROGRAMFILES(X86)` (nem `PROGRAMDATA`, `APPDATA`, `PROGRAMFILES`). No .NET Core, o NuGet resolve a pasta de configuração machine-wide lendo **`PROGRAMFILES(X86)`** via `Environment.GetEnvironmentVariable`; sem a variável, `Path.Combine(null, "NuGet")` lança `ArgumentNullException`.

**Solution:** Executar os comandos `dotnet` com as variáveis definidas e sem reutilização de nós do MSBuild (nós antigos mantêm o ambiente antigo):

```bash
env 'PROGRAMFILES(X86)=C:\Program Files (x86)' 'PROGRAMFILES=C:\Program Files' \
    'PROGRAMDATA=C:\ProgramData' 'APPDATA=C:\Users\<user>\AppData\Roaming' \
    'LOCALAPPDATA=C:\Users\<user>\AppData\Local' \
    MSBUILDDISABLENODEREUSE=1 \
    dotnet restore backend/CaronaAlvinegra.sln
```

Se o erro persistir após definir as variáveis, rodar `dotnet build-server shutdown` (nós do MSBuild reaproveitados preservam o ambiente de quando foram iniciados).

**Takeaway:** Antes de concluir que um projeto está quebrado, isolar a falha no toolchain: `dotnet nuget list source` falhando indica ambiente/NuGet, não código. Em máquinas Windows com ambiente enxuto, prefixar os comandos `dotnet` com as variáveis de diretórios padrão e `MSBUILDDISABLENODEREUSE=1`. O repositório fixa o SDK em `global.json` (9.0.319), então não é necessário trocar de SDK para diagnosticar.

---

## L2: Templates do SDK .NET 10 geram `.slnx` e não `.sln`

**Date:** 2026-10-19
**Category:** tooling

**Problem:** `dotnet new sln -n CaronaAlvinegra -o backend` gerou `backend/CaronaAlvinegra.slnx` (formato novo), enquanto o Spec 10 exige `backend/CaronaAlvinegra.sln` (formato clássico usado por todas as referências e pelo Spec 100).

**Solution:** Recriar com `dotnet new sln -n CaronaAlvinegra -o backend --format sln` e remover o `.slnx`. O `global.json` com o SDK 9.0.319 também evita o comportamento novo por padrão.

**Takeaway:** Sempre usar `--format sln` ao criar soluções neste projeto (ou garantir o `global.json` com SDK 9), para manter o caminho `backend/CaronaAlvinegra.sln` estável entre máquinas e containers.

---

## L3: Npgsql rejeita `DateTime` não-UTC em `timestamp with time zone`

**Date:** 2026-10-31
**Category:** persistence

**Problem:** `Jogos.Data` é mapeada por convenção para `timestamp with time zone`. Um JSON de data sem fuso (`"2026-10-07"` ou `"2026-10-07T00:00:00"`) desserializa como `DateTimeKind.Unspecified`; o Npgsql 9 rejeita esse valor no `SaveChanges` (`Cannot write DateTime with Kind=Unspecified...`), fazendo o `POST /api/jogos` falhar com 500.

**Solution:** Normalizar para UTC no `JogoService` antes de criar/atualizar: `Utc` permanece, `Local` usa `ToUniversalTime()`, `Unspecified` recebe `DateTime.SpecifyKind(data, DateTimeKind.Utc)`. A parte de data do calendário é preservada (00:00Z).

**Takeaway:** Qualquer propriedade `DateTime` persistida em PostgreSQL via Npgsql deve chegar ao `SaveChanges` como `Kind=Utc`. Normalizar no caso de uso (Application) e cobrir com teste a conversão de `Unspecified`.

---

## L4: Horário de saída é horário local de Brasília, não UTC

**Date:** 2026-10-31
**Category:** business-rule

**Problem:** `Jogo.Data` é persistida em UTC (L3), mas `HorarioSaida` é um horário de calendário local (Petrópolis, UTC-3). Comparar `DateTime.Now` com `Jogo.Data.Date + HorarioSaida` faz a janela de 48h depender do fuso do servidor: num container em UTC, o corte erra em 3 horas.

**Solution:** No `PagamentoService`, converter o momento do jogo para UTC explicitamente (`momentoLocal - (-3h)`) e comparar com `DateTime.UtcNow`.

**Takeaway:** Nunca comparar horários de calendário locais com `DateTime.Now`/`UtcNow` sem explicitar o fuso. O app é de Petrópolis: horário de Brasília = UTC-3, sem DST desde 2019.

---

## L5: `docker image ls` superestima tamanho no image store containerd

**Date:** 2026-12-13
**Category:** tooling

**Problem:** O NFR-004 do Spec 100 exige imagem de frontend ≤ 100 MB, mas `docker image ls` exibiu
`103MB` para uma imagem cujo conteúdo próprio soma ~0,3 MB (`dist` = 283 kB, `nginx.conf` = 20,5 kB).
A imagem base `nginx:alpine` isolada (`FROM nginx:alpine` sem mais nada) mede 102.161.290 bytes no
Docker Desktop com o snapshotter containerd — o store contabiliza camadas comprimidas e descompactadas,
inflando o valor. O tamanho oficial descompactado da `nginx:alpine` amd64 é ~50 MB.

**Solution:** Medir com `docker image inspect <img> --format '{{.Size}}'` (bytes exatos) e explicitar a
unidade ao comparar com um limite. `102.548.883` bytes = 97,8 MiB (passa em MiB) e 102,5 MB decimal
(não passa em MB). Registrar a medição e a unidade na evidência do smoke test.

**Takeaway:** Antes de mudar uma imagem base para "cumprir" um limite de tamanho, medir a base isolada
(`docker build -t tmp - <<< 'FROM <base>'`). Se a base sozinha já estoura o limite, o problema é de
medição/ambiente, não de implementação — documentar em vez de trocar a base exigida pelo spec.

---

## L6: EF Core emite UPDATE (0 linhas) para entidade nova em agregado já rastreado

**Date:** 2026-12-13
**Category:** persistence

**Problem:** `POST /api/jogos/{id}/alocacao/vans` e `/alocacao/spins` retornavam 500 com
`DbUpdateConcurrencyException: The database operation was expected to affect 1 row(s), but actually
affected 0 row(s)`. O EF gerava `UPDATE "VansAlocadas" ... WHERE "Id" = @p4` para uma **van recém-criada**.
Causa: a entidade tem `Id = Guid.NewGuid()` no construtor; ao ser inserida na coleção de uma `Alocacao`
que já estava sendo rastreada, a descoberta por navegação (snapshot/DetectChanges) tratou a chave
preenchida como "entidade existente" e marcou o estado como `Modified`. O padrão antigo (`new Alocacao`
+ `AddAsync` do agregado inteiro) nunca expunha o problema, porque o grafo inteiro era novo.

**Solution:** Marcar o estado explicitamente no repositório:

```csharp
public void AddVan(VanAlocada van) => _context.Set<VanAlocada>().Add(van);
public void AddSpin(SpinAlocado spin) => _context.Set<SpinAlocado>().Add(spin);
```

Chamar `AddVan`/`AddSpin` logo após `alocacao.AdicionarVan(...)`/`DefinirSpin(...)`; o FK sombra
(`AlocacaoId`) é preenchido pela fixup de navegação antes do `SaveChangesAsync`.

**Takeaway:** em EF Core, adicionar uma entidade **nova com PK já atribuída** a uma navegação de um
agregado rastreado não é confiável: use `DbSet.Add`/`Set<T>().Add` para forçar `Added`. Testar o caminho
de inserção em agregado existente (não só o de criação do agregado inteiro) — testes de unidade com fakes
não pegam isso; só o E2E com PostgreSQL pegou.

---

## L7: Introduzir papéis no Identity tranca o admin legado fora do sistema

**Problem (Spec 370, produção):** antes do Spec 370 o back-office não tinha papéis — todo usuário
logado era admin. Depois do deploy, `AuthController.Login` passou a exigir papel (`403 Usuário sem
perfil de acesso.`) e o `AdminSeeder` só atribui `Admin` ao e-mail de `SeedAdmin:Email`. O admin que
já existia no banco ficou sem papel nenhum e ninguém conseguiu entrar (não há tela para isso: o login
é bloqueado antes de qualquer token).

**Solution:** o seed de startup se auto-repara (`UsuarioService.GarantirAdministradorAsync`): se
**não existe nenhum Admin**, promove o usuário de `SeedAdmin:Email` (se configurado e existente) ou,
na falta dele, o **único** usuário sem papel; se houver mais de um candidato, não adivinha e registra
`Nenhum usuário com papel Admin: defina SeedAdmin__Email ...` no log. E, **havendo Admin, o seed não
cria nem toca em usuário nenhum** (o `SeedAdmin__Email` só é conta de bootstrap de instalação nova) —
senão, ao trocar as credenciais do admin pela tela/API, o próximo deploy recriaria a conta antiga
com a senha antiga.

**Takeaway:** toda mudança que passe a exigir dado de autorização (papéis, claims, vínculos) precisa
de um caminho de reparo idempotente no startup para os registros criados antes dela — e de um log
explícito do que foi reparado. Testar simulando o banco legado (apagar `AspNetUserRoles` e reiniciar),
não só o fluxo de criação novo.

---

(Add more lessons as they are discovered during development.)
