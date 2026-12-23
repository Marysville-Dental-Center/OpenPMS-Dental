-- Card tokens in stored audit texts are removed
--
-- Fork migration step 2026122310 (package ANS-LEDGER, docs/port-notes/ANS-LEDGER.md; owner, 2026-12-23: "Remove the tokens only", and for a
-- deleted card's token in X-Web's answer "Yes, remove"). A token charges a saved card at its processor. Open Dental, and this program up to
-- 0.5.3, wrote tokens in clear in three places. Edit Credit Card's audit trail entry (PermType 213) had the lines "XChargeToken changed from:
-- <old> to <new>.", and the same for PayConnectToken and PaySimpleToken: each becomes "XChargeToken changed.", as the program writes it now, and
-- the entry keeps its date, user, patient and other lines. An X-Web answer to a card's deletion had the whole card in its note, "Deleted
-- CreditCard: {...}": it becomes "Deleted CreditCard: <CreditCardNum>". And that answer (TransactionStatus 9, card deleted) had the token in its
-- Alias, which becomes empty, unless the card's row is still there or a saved card still has the token; the Alias of every other answer
-- (payments, returns, saved cards) stays. Patients' names in other entries stay. This changes rows of Open Dental's tables, once, by the owner's
-- decision, and only a backup can undo it. A line is taken to its end, whatever it holds; every line of such an entry has " changed from: ", so a
-- following line with text and without those words belongs to the value and goes with it. The old hash of such an entry goes first: it has no
-- key, so a guessed token could be checked against it. Cut off anywhere or run again, the step ends the same. The log gives counts only. No table
-- or column changes.

-- log: Deleted the old hashes of the audit trail entries below ({rows} rows)
DELETE `securityloghash` FROM `securityloghash` INNER JOIN `securitylog` ON `securitylog`.`SecurityLogNum`=`securityloghash`.`SecurityLogNum`
WHERE `securitylog`.`PermType`=213 AND `securitylog`.`LogText` REGEXP '(?-i)(?<![^\\r\\n])(XChargeToken|PayConnectToken|PaySimpleToken) changed from: [^\\r\\n]*(?:[\\r\\n]+(?![^\\r\\n]* changed from: )[^\\r\\n]+)*';

-- log: Removed the card tokens from the audit trail entries of credit cards ({rows} rows)
UPDATE `securitylog` SET `LogText`=REGEXP_REPLACE(`LogText`,'(?-i)(?<![^\\r\\n])(XChargeToken|PayConnectToken|PaySimpleToken) changed from: [^\\r\\n]*(?:[\\r\\n]+(?![^\\r\\n]* changed from: )[^\\r\\n]+)*','\\1 changed.')
WHERE `PermType`=213 AND `LogText` REGEXP '(?-i)(?<![^\\r\\n])(XChargeToken|PayConnectToken|PaySimpleToken) changed from: [^\\r\\n]*(?:[\\r\\n]+(?![^\\r\\n]* changed from: )[^\\r\\n]+)*';

-- log: Removed the card from the notes of the X-Web answers that deleted one ({rows} rows)
UPDATE `xwebresponse` SET `PayNote`=REGEXP_REPLACE(`PayNote`,'(?s-i)^Deleted CreditCard: [{](?:.*?"CreditCardNum":([0-9]+))?.*$','Deleted CreditCard: \\1')
WHERE `PayNote` REGEXP '(?s-i)^Deleted CreditCard: [{]';

-- log: Removed the card's token from the X-Web answers that deleted one ({rows} rows)
UPDATE `xwebresponse` SET `Alias`=''
WHERE `Alias`<>'' AND `TransactionStatus`=9 AND `PayNote` REGEXP '(?s-i)^Deleted CreditCard: '
AND NOT EXISTS (SELECT 1 FROM `creditcard` WHERE `creditcard`.`XChargeToken`=`xwebresponse`.`Alias` OR `xwebresponse`.`PayNote`=CONCAT('Deleted CreditCard: ',`creditcard`.`CreditCardNum`));
