/*
The numbers of a practice that a move must not change: a name and a value in each line. Run in the practice's database before the move (into source-numbers.tsv) and in the moved one
(MovedPracticeRealServerTests). It only reads, and needs nothing that one of the two doesn't have: only tables and columns of Open Dental 25.3 to 26.2.

The balance of a family is reckoned here from its rows, as the Account does (Ledgers.GetTransQueryString), for 25 families without payment plans or unearned money, those that
owe something or have a credit first.

Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
*/
WITH money AS (
  SELECT p.Guarantor,x.ProcFee*GREATEST(1,x.UnitQty+x.BaseUnits) AS Amount FROM procedurelog x INNER JOIN patient p ON p.PatNum=x.PatNum WHERE x.ProcStatus=2
  UNION ALL SELECT p.Guarantor,x.AdjAmt FROM adjustment x INNER JOIN patient p ON p.PatNum=x.PatNum
  UNION ALL SELECT p.Guarantor,-x.SplitAmt FROM paysplit x INNER JOIN patient p ON p.PatNum=x.PatNum
  UNION ALL SELECT p.Guarantor,-x.InsPayAmt-x.WriteOff FROM claimproc x INNER JOIN patient p ON p.PatNum=x.PatNum LEFT JOIN procedurelog y ON y.ProcNum=x.ProcNum
    WHERE x.Status IN (1,4,5,7) AND (x.ProcNum=0 OR y.ProcStatus=2)
), family AS (
  SELECT g.PatNum AS Guarantor FROM patient g
  WHERE g.Guarantor=g.PatNum AND g.PatStatus=0
    AND EXISTS(SELECT 1 FROM patient p INNER JOIN procedurelog x ON x.PatNum=p.PatNum WHERE p.Guarantor=g.PatNum AND x.ProcStatus=2)
    AND EXISTS(SELECT 1 FROM patient p INNER JOIN paysplit x ON x.PatNum=p.PatNum WHERE p.Guarantor=g.PatNum)
    AND NOT EXISTS(SELECT 1 FROM patient p INNER JOIN payplan x ON x.PatNum=p.PatNum OR x.Guarantor=p.PatNum WHERE p.Guarantor=g.PatNum)
    AND NOT EXISTS(SELECT 1 FROM patient p INNER JOIN paysplit x ON x.PatNum=p.PatNum WHERE p.Guarantor=g.PatNum AND (x.PayPlanNum<>0 OR x.UnearnedType<>0))
    AND NOT EXISTS(SELECT 1 FROM patient p INNER JOIN claimproc x ON x.PatNum=p.PatNum WHERE p.Guarantor=g.PatNum AND x.PayPlanNum<>0)
  ORDER BY ROUND((SELECT SUM(m.Amount) FROM money m WHERE m.Guarantor=g.PatNum),2)<>0 DESC,g.PatNum LIMIT 25
)
SELECT CONCAT('patients, status ',PatStatus) AS Name,CAST(COUNT(*) AS CHAR) AS Value FROM patient GROUP BY PatStatus
UNION ALL SELECT 'families',CAST(COUNT(DISTINCT Guarantor) AS CHAR) FROM patient
UNION ALL SELECT CONCAT('appointments, status ',AptStatus),CAST(COUNT(*) AS CHAR) FROM appointment GROUP BY AptStatus
UNION ALL SELECT CONCAT('procedures, status ',ProcStatus),CAST(COUNT(*) AS CHAR) FROM procedurelog GROUP BY ProcStatus
UNION ALL SELECT 'fees of completed procedures',CAST(CAST(SUM(ProcFee*GREATEST(1,UnitQty+BaseUnits)) AS DECIMAL(14,2)) AS CHAR) FROM procedurelog WHERE ProcStatus=2
UNION ALL SELECT 'payments',CAST(COUNT(*) AS CHAR) FROM payment
UNION ALL SELECT 'money of payments',CAST(CAST(SUM(PayAmt) AS DECIMAL(14,2)) AS CHAR) FROM payment
UNION ALL SELECT 'splits',CAST(COUNT(*) AS CHAR) FROM paysplit
UNION ALL SELECT 'money of splits',CAST(CAST(SUM(SplitAmt) AS DECIMAL(14,2)) AS CHAR) FROM paysplit
UNION ALL SELECT 'adjustments',CAST(COUNT(*) AS CHAR) FROM adjustment
UNION ALL SELECT 'money of adjustments',CAST(CAST(SUM(AdjAmt) AS DECIMAL(14,2)) AS CHAR) FROM adjustment
UNION ALL SELECT CONCAT('claims, status ',COALESCE(ClaimStatus,'(none)')),CAST(COUNT(*) AS CHAR) FROM claim GROUP BY ClaimStatus
UNION ALL SELECT 'fees of claims',CAST(CAST(SUM(ClaimFee) AS DECIMAL(14,2)) AS CHAR) FROM claim
UNION ALL SELECT 'insurance checks',CAST(COUNT(*) AS CHAR) FROM claimpayment
UNION ALL SELECT 'money of insurance',CAST(CAST(SUM(InsPayAmt) AS DECIMAL(14,2)) AS CHAR) FROM claimproc WHERE Status IN (1,4,5,7)
UNION ALL SELECT 'insurance plans',CAST(COUNT(*) AS CHAR) FROM insplan
UNION ALL SELECT 'patients with insurance',CAST(COUNT(DISTINCT PatNum) AS CHAR) FROM patplan
UNION ALL SELECT 'treatment plans',CAST(COUNT(*) AS CHAR) FROM treatplan
UNION ALL SELECT 'recalls',CAST(COUNT(*) AS CHAR) FROM recall
UNION ALL SELECT 'notes of procedures',CAST(COUNT(*) AS CHAR) FROM procnote
UNION ALL SELECT 'communications',CAST(COUNT(*) AS CHAR) FROM commlog
UNION ALL SELECT 'images',CAST(COUNT(*) AS CHAR) FROM document
UNION ALL SELECT 'prescriptions',CAST(COUNT(*) AS CHAR) FROM rxpat
UNION ALL SELECT 'tasks',CAST(COUNT(*) AS CHAR) FROM task
UNION ALL SELECT 'users',CAST(COUNT(*) AS CHAR) FROM userod
UNION ALL SELECT CONCAT('family ',f.Guarantor,', members'),CAST(COUNT(*) AS CHAR) FROM family f INNER JOIN patient p ON p.Guarantor=f.Guarantor GROUP BY f.Guarantor
UNION ALL SELECT CONCAT('family ',f.Guarantor,', appointments'),CAST(COUNT(x.AptNum) AS CHAR) FROM family f INNER JOIN patient p ON p.Guarantor=f.Guarantor LEFT JOIN appointment x ON x.PatNum=p.PatNum
  GROUP BY f.Guarantor
UNION ALL SELECT CONCAT('family ',f.Guarantor,', completed procedures'),CAST(COUNT(*) AS CHAR) FROM family f INNER JOIN patient p ON p.Guarantor=f.Guarantor INNER JOIN procedurelog x ON x.PatNum=p.PatNum
  WHERE x.ProcStatus=2 GROUP BY f.Guarantor
UNION ALL SELECT CONCAT('family ',f.Guarantor,', claims'),CAST(COUNT(x.ClaimNum) AS CHAR) FROM family f INNER JOIN patient p ON p.Guarantor=f.Guarantor LEFT JOIN claim x ON x.PatNum=p.PatNum GROUP BY f.Guarantor
UNION ALL SELECT CONCAT('family ',f.Guarantor,', balance'),CAST(CAST(SUM(m.Amount) AS DECIMAL(14,2)) AS CHAR) FROM family f INNER JOIN money m ON m.Guarantor=f.Guarantor GROUP BY f.Guarantor
ORDER BY 1
