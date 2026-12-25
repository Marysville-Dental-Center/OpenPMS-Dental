/*
What is not off, one line each: no row means that nothing in this database reaches outside. For the start of the API trial (tools/ApiTrial/README.md); it only reads.

SET @trial_hl7 to the beginning of the folders that an HL7 interface may have (the trial's own), or to '' when none may be on.

Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
*/
SELECT CONCAT('program link: ',ProgName) AS NotOff FROM program WHERE Enabled<>0
UNION ALL SELECT CONCAT('e-mail account ',EmailAddressNum) FROM emailaddress WHERE SMTPserver<>'' OR Pop3ServerIncoming<>'' OR AccessToken<>'' OR RefreshToken<>'' OR DownloadInbox<>0
UNION ALL SELECT CONCAT('clearinghouse ',ClearinghouseNum) FROM clearinghouse WHERE LoginID<>'' OR Password<>'' OR IsClaimExportAllowed<>0 OR IsEraDownloadAllowed<>0 OR IsAttachmentSendAllowed<>0 OR EnableXConnect<>0
UNION ALL SELECT CONCAT('electronic statements ',EbillNum) FROM ebill WHERE ElectUserName<>'' OR ElectPassword<>''
UNION ALL SELECT CONCAT('texting of clinic ',ClinicNum) FROM clinic WHERE SmsContractDate>'1880-01-01'
UNION ALL SELECT CONCAT('texting number ',SmsPhoneNum) FROM smsphone
UNION ALL SELECT CONCAT('stored card ',CreditCardNum) FROM creditcard WHERE XChargeToken<>'' OR PayConnectToken<>'' OR PaySimpleToken<>''
UNION ALL SELECT CONCAT('HL7 interface ',HL7DefNum) FROM hl7def WHERE IsEnabled<>0
  AND NOT (@trial_hl7<>'' AND ModeTx=0 AND LEFT(IncomingFolder,CHAR_LENGTH(@trial_hl7))=@trial_hl7 AND LEFT(OutgoingFolder,CHAR_LENGTH(@trial_hl7))=@trial_hl7 AND LOCATE('..',CONCAT(IncomingFolder,OutgoingFolder))=0)
UNION ALL SELECT CONCAT('setting: ',PrefName) FROM preference WHERE (PrefName IN ('ApptConfirmAutoEnabled','ApptRemindAutoEnabled','ApptThankYouAutoEnabled','BillingUseElectronic','EConnectorEnabled','EServiceListenerEnabled',
    'PatientPortalInviteEnabled','RecurringChargesAutomatedEnabled','SupplementalBackupEnabled','WebSchedAsapEnabled','WebSchedNewPatApptEnabled') AND ValueString NOT IN ('','0'))
  OR (PrefName IN ('BillingElectPassword','BillingElectUserName','EClipboardClinicsSignedUp','EmailPassword','EmailSMTPserver','EmailUsername','NistTimeServerUrl','SmsContractDate','SmsContractName','UpdateServerAddress','WebServiceHQServerURL') AND ValueString<>'');
