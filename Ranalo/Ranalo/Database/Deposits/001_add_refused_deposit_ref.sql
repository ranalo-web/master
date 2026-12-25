-- Deposits/001: remember a deposit code the website sent that the order sync
-- refused (DepositCodeGuard), so the order page can say why the website and
-- the app show different codes.
--
-- After 24 Dec 2026: Customer C's enrolled order 20504 was edited on the
-- website to Customer A's deposit (paid to his ID). The sync now keeps her
-- own code and records the refused one here.
--
-- Safe to run more than once. The app works without it (no warning shown).

IF COL_LENGTH('dbo.Woo_Orders', 'RefusedDepositRef') IS NULL
    ALTER TABLE dbo.Woo_Orders ADD RefusedDepositRef NVARCHAR(50) NULL;
GO

IF COL_LENGTH('dbo.Woo_Orders', 'RefusedDepositAt') IS NULL
    ALTER TABLE dbo.Woo_Orders ADD RefusedDepositAt DATETIME2 NULL;
GO

-- Check: both columns present.
SELECT COL_LENGTH('dbo.Woo_Orders', 'RefusedDepositRef') AS RefusedDepositRef,
       COL_LENGTH('dbo.Woo_Orders', 'RefusedDepositAt') AS RefusedDepositAt;
