/*
Made-up values where the OpenPMS API leaves one out of its lists (docs/port-notes/READS-L1.md, "Who reads a left-out column today"): passwords, keys and numbers that a list never tells. Without one stored, a window that stops at
such a column opens as if nothing were wrong. Each is a plain text, "sample-...", that opens nothing: no link, account or connection is on (outside-connections.sql, which runs after this).
Only what is empty gets one, and never the rows of old-rows.sql and column-rows.sql (7000000 to 7999999), which are about empty values.
Not here, because outside-connections.sql takes them for a connection that is not off: the sign-in of a clearinghouse and of electronic statements, the tokens of an e-mail account and of a card, and the preferences BillingElectPassword
and EmailPassword. Nor a user's password and what the kit gives the trial's own users, QuickBooks Online (a stored token is a connection), DistributorKey and Provider.EcwID (each turns the program into another one).
Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
*/
/* These two forms are how the program itself keeps some of them, and it takes a plain text there for a damaged one: X-Charge's and an e-mail account's password ("sample-password"), and those of prescription monitoring (the text of
tests/CryptoTests/SecretsTests.cs). */
SET @readsample='adEoQZVxJ8ZgHEzrd2yxmQ==',@readsealed='osd1$AAECAwQFBgcICQoLDA0OD+XLPQt/psHvhUOgHfBgyB+3gL/iNZui4su70t9kGZa/Hnd/Dh2S4abCA4K8NjKL0UgNr1NOaQ7UxRpegshU5rY=';
UPDATE programproperty INNER JOIN program ON program.ProgramNum=programproperty.ProgramNum SET PropertyValue=@readsample
  WHERE PropertyValue='' AND Enabled=0 AND ProgName='Xcharge' AND PropertyDesc='Password' AND ProgramPropertyNum NOT BETWEEN 7000000 AND 7999999;
UPDATE programproperty INNER JOIN program ON program.ProgramNum=programproperty.ProgramNum SET PropertyValue=@readsealed
  WHERE PropertyValue='' AND Enabled=0 AND ProgName IN ('PDMP','Bamboo') AND PropertyDesc LIKE '%Password' AND ProgramPropertyNum NOT BETWEEN 7000000 AND 7999999;
UPDATE programproperty INNER JOIN program ON program.ProgramNum=programproperty.ProgramNum SET PropertyValue=LEFT(CONCAT('sample-',LOWER(REPLACE(TRIM(PropertyDesc),' ','-'))),60)
  WHERE PropertyValue='' AND Enabled=0 AND ProgName<>'QuickBooksOnline' AND ProgramPropertyNum NOT BETWEEN 7000000 AND 7999999
  AND (IsMasked<>0 OR IsHighSecurity<>0 OR PropertyDesc REGEXP 'pass|key|secret|token|user ?name');
UPDATE preference SET ValueString=LEFT(CONCAT('sample-',LOWER(PrefName)),60) WHERE ValueString='' AND PrefName IN ('ArchiveKey','ArchivePassHash','BroadcasterErrorAlertEmailSecret','CanadaODAMemberPass','CentralManagerPassHash',
  'CentralManagerPassSalt','CentralManagerSyncCode','CustomersHQMySqlPassHash','EHREmailPassword','HQVideoToken','HelpKey','MassEmailSecret','NewCropPassword','PracticeBankNumber','ReadOnlyServerMySqlPassHash','RegistrationKey',
  'ReportingServerMySqlPassHash','ServicesHqMySqpPasswordObf','TerminalClosePassword','TrojanExpressCollectPassword','UpdateStreamLinePassword','UpdateWebProxyPassword','VoiceMailSMB2Password');
INSERT INTO forksetting (SettingKey,SettingValue) SELECT 'DxcPartnerClient','sample-client' FROM DUAL WHERE NOT EXISTS(SELECT 1 FROM forksetting WHERE SettingKey='DxcPartnerClient');
INSERT INTO forksetting (SettingKey,SettingValue) SELECT 'DxcPartnerServiceID','sample-service' FROM DUAL WHERE NOT EXISTS(SELECT 1 FROM forksetting WHERE SettingKey='DxcPartnerServiceID');
UPDATE clearinghouse SET ISA02='sample-is2' WHERE ISA02='' AND ClearinghouseNum NOT BETWEEN 7000000 AND 7999999;
UPDATE clearinghouse SET ISA04='sample-is4' WHERE ISA04='' AND ClearinghouseNum NOT BETWEEN 7000000 AND 7999999;
UPDATE clearinghouse SET SenderTIN='sample-tin' WHERE SenderTIN='' AND ClearinghouseNum NOT BETWEEN 7000000 AND 7999999;
UPDATE emailaddress SET EmailPassword=@readsample WHERE EmailPassword='' AND EmailAddressNum NOT BETWEEN 7000000 AND 7999999;
UPDATE hl7def SET SftpPassword='sample-password' WHERE SftpPassword='' AND HL7DefNum NOT BETWEEN 7000000 AND 7999999;
UPDATE account SET BankNumber=CONCAT('sample-bank-',AccountNum) WHERE BankNumber='' AND AcctType=0 AND AccountNum NOT BETWEEN 7000000 AND 7999999;
UPDATE clinic SET BankNumber=CONCAT('sample-bank-',ClinicNum) WHERE BankNumber='' AND ClinicNum NOT BETWEEN 7000000 AND 7999999;
UPDATE clinic SET MedLabAccountNum=CONCAT('sample-',ClinicNum) WHERE MedLabAccountNum='' AND ClinicNum NOT BETWEEN 7000000 AND 7999999;
UPDATE employee SET PayrollID=CONCAT('sample-',EmployeeNum) WHERE PayrollID='' AND EmployeeNum NOT BETWEEN 7000000 AND 7999999;
UPDATE employee SET WirelessPhone=CONCAT('(206)555-01',LPAD(EmployeeNum MOD 100,2,'0')) WHERE WirelessPhone='' AND EmployeeNum NOT BETWEEN 7000000 AND 7999999;
UPDATE employee SET EmailPersonal=CONCAT('sample-',EmployeeNum,'@example.com') WHERE EmailPersonal='' AND EmployeeNum NOT BETWEEN 7000000 AND 7999999;
UPDATE provider SET SSN='sample-ssn' WHERE SSN='' AND ProvNum NOT BETWEEN 7000000 AND 7999999;
UPDATE provider SET StateLicense=LEFT(CONCAT('sample-',ProvNum),15) WHERE StateLicense='' AND ProvNum NOT BETWEEN 7000000 AND 7999999;
UPDATE provider SET DEANum=LEFT(CONCAT('sample-',ProvNum),15) WHERE DEANum='' AND ProvNum NOT BETWEEN 7000000 AND 7999999;
UPDATE provider SET StateRxID=CONCAT('sample-',ProvNum) WHERE StateRxID='' AND ProvNum NOT BETWEEN 7000000 AND 7999999;
UPDATE provider SET MedicaidID=LEFT(CONCAT('sample-',ProvNum),20) WHERE MedicaidID='' AND ProvNum NOT BETWEEN 7000000 AND 7999999;
UPDATE referral SET SSN='sampl-ssn' WHERE SSN='' AND IsDoctor<>0 AND ReferralNum NOT BETWEEN 7000000 AND 7999999;
UPDATE providererx SET UserId='sample-user' WHERE UserId='' AND ProviderErxNum NOT BETWEEN 7000000 AND 7999999;
UPDATE userod SET BadgeId=CONCAT('sample-badge-',UserNum) WHERE BadgeId='' AND UserName NOT LIKE 'trial.%' AND UserNum NOT BETWEEN 7000000 AND 7999999;
UPDATE userod SET MobileWebPin='sample-pin' WHERE MobileWebPin='' AND UserName NOT LIKE 'trial.%' AND UserNum NOT BETWEEN 7000000 AND 7999999;
UPDATE userod SET EClipboardClinicalPin='sample-pin' WHERE EClipboardClinicalPin='' AND UserName NOT LIKE 'trial.%' AND UserNum NOT BETWEEN 7000000 AND 7999999;
