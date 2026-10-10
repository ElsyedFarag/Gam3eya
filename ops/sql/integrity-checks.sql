-- Read-only financial integrity checks. Safe to run against production.
-- Every check returns the number of VIOLATING rows: the expected value is 0.
--
--   sqlcmd -S <server> -d <db> -U <user> -i ops/sql/integrity-checks.sql
--
-- Used by ops/restore-drill.sh after restoring a backup, and worth running on
-- the live database weekly. NOTE: the DEMO seed data (Development only) gives
-- wallets/installments balances with no history, so wallet_ledger_drift and
-- installment_paid_vs_allocations will flag a seeded dev database - that is
-- expected there and never in real data.
SET NOCOUNT ON;

CREATE TABLE #r (check_name nvarchar(80) NOT NULL, violations int NOT NULL, severity nvarchar(10) NOT NULL);

-- 1. No wallet may ever be negative.
INSERT #r SELECT 'negative_wallet_balance', COUNT(*), 'CRITICAL'
FROM Wallets WHERE IsDeleted = 0 AND Balance < 0;

-- 2. balance == sum of its ledger rows (every cent moves through the ledger).
INSERT #r SELECT 'wallet_ledger_drift', COUNT(*), 'CRITICAL'
FROM Wallets w
WHERE w.IsDeleted = 0
  AND w.Balance <> ISNULL((SELECT SUM(t.Amount) FROM WalletTransactions t
                           WHERE t.UserId = w.UserId AND t.IsDeleted = 0), 0);

-- 3. No ledger row records a negative balance.
INSERT #r SELECT 'ledger_negative_balance_after', COUNT(*), 'CRITICAL'
FROM WalletTransactions WHERE IsDeleted = 0 AND BalanceAfter < 0;

-- 4. A rejected withdrawal is refunded exactly once.
INSERT #r SELECT 'rejected_withdrawal_not_refunded_once', COUNT(*), 'CRITICAL'
FROM WalletWithdrawalRequests w
WHERE w.IsDeleted = 0 AND w.Status = 'Rejected'
  AND (SELECT COUNT(*) FROM WalletTransactions t
       WHERE t.ReferenceId = w.Id AND t.Type = 'Refund' AND t.IsDeleted = 0) <> 1;

-- 5. A completed withdrawal is never refunded (money already left).
INSERT #r SELECT 'completed_withdrawal_refunded', COUNT(*), 'CRITICAL'
FROM WalletWithdrawalRequests w
WHERE w.IsDeleted = 0 AND w.Status = 'Completed'
  AND EXISTS (SELECT 1 FROM WalletTransactions t
              WHERE t.ReferenceId = w.Id AND t.Type = 'Refund' AND t.IsDeleted = 0);

-- 6. Every withdrawal request has its debit.
INSERT #r SELECT 'withdrawal_without_debit', COUNT(*), 'CRITICAL'
FROM WalletWithdrawalRequests w
WHERE w.IsDeleted = 0
  AND NOT EXISTS (SELECT 1 FROM WalletTransactions t
                  WHERE t.ReferenceId = w.Id AND t.Type = 'Withdrawal' AND t.IsDeleted = 0);

-- 7. A completed top-up must point at the ledger row that credited it.
INSERT #r SELECT 'completed_topup_without_credit', COUNT(*), 'CRITICAL'
FROM WalletTopUpTransactions
WHERE IsDeleted = 0 AND Status = 'Completed' AND WalletTransactionId IS NULL;

-- 8. An installment is never paid beyond what it asks for.
INSERT #r SELECT 'installment_overpaid', COUNT(*), 'CRITICAL'
FROM Installments WHERE IsDeleted = 0 AND PaidAmount > Amount;

-- 9. Installment progress == sum of its live (non-reversed) allocations.
INSERT #r SELECT 'installment_paid_vs_allocations', COUNT(*), 'HIGH'
FROM Installments i
WHERE i.IsDeleted = 0
  AND i.PaidAmount <> ISNULL((
        SELECT SUM(a.AllocatedAmount)
        FROM PaymentAllocations a
        JOIN Payments p ON p.Id = a.PaymentId
        WHERE a.InstallmentId = i.Id AND a.IsDeleted = 0
          AND p.IsDeleted = 0 AND p.IsReversed = 0), 0);

-- 10. A payment's amount == the sum of its allocations.
INSERT #r SELECT 'payment_amount_vs_allocations', COUNT(*), 'HIGH'
FROM Payments p
WHERE p.IsDeleted = 0
  AND p.Amount <> ISNULL((SELECT SUM(a.AllocatedAmount) FROM PaymentAllocations a
                          WHERE a.PaymentId = p.Id AND a.IsDeleted = 0), 0);

SELECT check_name, violations, severity,
       CASE WHEN violations = 0 THEN 'OK' ELSE 'FAIL' END AS result
FROM #r ORDER BY CASE WHEN violations = 0 THEN 1 ELSE 0 END, severity, check_name;

-- Row counts: a restore that "worked" but came back (nearly) empty is the
-- other classic failure, so the drill prints these for a human to sanity-check.
SELECT 'Users' AS tbl, COUNT(*) AS rows_ FROM Users
UNION ALL SELECT 'Groups', COUNT(*) FROM Groups
UNION ALL SELECT 'Payments', COUNT(*) FROM Payments
UNION ALL SELECT 'Wallets', COUNT(*) FROM Wallets
UNION ALL SELECT 'WalletTransactions', COUNT(*) FROM WalletTransactions
UNION ALL SELECT 'AuditLogs', COUNT(*) FROM AuditLogs;

DECLARE @fail int = (SELECT COUNT(*) FROM #r WHERE violations > 0);
DROP TABLE #r;
-- Machine-readable last line for the drill script.
SELECT 'INTEGRITY_FAILED_CHECKS=' + CAST(@fail AS varchar(10)) AS summary;
