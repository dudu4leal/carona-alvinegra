START TRANSACTION;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261222002419_AddPagamentoPagoEm') THEN
    ALTER TABLE "Pagamentos" ADD "PagoEm" timestamp with time zone;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261222002419_AddPagamentoPagoEm') THEN
    INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
    VALUES ('20261222002419_AddPagamentoPagoEm', '9.0.21');
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261222014450_AddCpfParticipante') THEN
    ALTER TABLE "Participantes" ADD "Cpf" character varying(11);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261222014450_AddCpfParticipante') THEN
    CREATE UNIQUE INDEX "IX_Participantes_Cpf" ON "Participantes" ("Cpf");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261222014450_AddCpfParticipante') THEN
    INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
    VALUES ('20261222014450_AddCpfParticipante', '9.0.21');
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261222020440_AddCheckinIdaEVolta') THEN
    ALTER TABLE "CheckinsEmbarque" RENAME COLUMN "Embarcou" TO "EmbarcouIda";
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261222020440_AddCheckinIdaEVolta') THEN
    ALTER TABLE "CheckinsEmbarque" RENAME COLUMN "HorarioCheckin" TO "HorarioIda";
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261222020440_AddCheckinIdaEVolta') THEN
    ALTER TABLE "CheckinsEmbarque" ADD "EmbarcouVolta" boolean NOT NULL DEFAULT FALSE;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261222020440_AddCheckinIdaEVolta') THEN
    ALTER TABLE "CheckinsEmbarque" ADD "HorarioVolta" timestamp with time zone;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261222020440_AddCheckinIdaEVolta') THEN
    INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
    VALUES ('20261222020440_AddCheckinIdaEVolta', '9.0.21');
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261222025302_AddEstadios') THEN
    ALTER TABLE "Jogos" ADD "EstadioId" uuid;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261222025302_AddEstadios') THEN
    CREATE TABLE "Estadios" (
        "Id" uuid NOT NULL,
        "Nome" character varying(100) NOT NULL,
        "Cidade" character varying(100) NOT NULL,
        CONSTRAINT "PK_Estadios" PRIMARY KEY ("Id")
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261222025302_AddEstadios') THEN
    CREATE INDEX "IX_Jogos_EstadioId" ON "Jogos" ("EstadioId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261222025302_AddEstadios') THEN
    CREATE UNIQUE INDEX "IX_Estadios_Nome_Cidade" ON "Estadios" ("Nome", "Cidade");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261222025302_AddEstadios') THEN
    ALTER TABLE "Jogos" ADD CONSTRAINT "FK_Jogos_Estadios_EstadioId" FOREIGN KEY ("EstadioId") REFERENCES "Estadios" ("Id") ON DELETE RESTRICT;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261222025302_AddEstadios') THEN
    INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
    VALUES ('20261222025302_AddEstadios', '9.0.21');
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261222033538_AddFinalizacaoJogo') THEN
    ALTER TABLE "Jogos" ADD "Finalizado" boolean NOT NULL DEFAULT FALSE;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261222033538_AddFinalizacaoJogo') THEN
    ALTER TABLE "Jogos" ADD "FinalizadoEm" timestamp with time zone;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261222033538_AddFinalizacaoJogo') THEN
    INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
    VALUES ('20261222033538_AddFinalizacaoJogo', '9.0.21');
    END IF;
END $EF$;
COMMIT;

