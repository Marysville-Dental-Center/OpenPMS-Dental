using System;
using System.IO;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Windows.Forms;
using CodeBase;
using System.Xml;
using System.Xml.XPath;
using System.Text.RegularExpressions;
using OpenPmsDentalBusiness.FileIO;

namespace OpenPmsDentalBusiness {
	public class EhrCCD {

		///<summary>OID: 2.16.840.1.113883.6.96</summary>
		private const string strCodeSystemSnomed="2.16.840.1.113883.6.96";
		///<summary>SNOMED CT</summary>
		private const string strCodeSystemNameSnomed="SNOMED CT";
		///<summary>OID: 2.16.840.1.113883.6.88</summary>
		private const string strCodeSystemRxNorm="2.16.840.1.113883.6.88";
		///<summary>RxNorm</summary>
		private const string strCodeSystemNameRxNorm="RxNorm";
		///<summary>OID: 2.16.840.1.113883.6.1</summary>
		private const string strCodeSystemLoinc="2.16.840.1.113883.6.1";
		///<summary>LOINC</summary>
		private const string strCodeSystemNameLoinc="LOINC";
		///<summary>OID: 2.16.840.1.113883.12.292</summary>
		private const string strCodeSystemCvx="2.16.840.1.113883.12.292";
		///<summary>CVX</summary>
		private const string strCodeSystemNameCvx="CVX";
		///<summary>OID: 2.16.840.1.113883.6.12</summary>
		private const string strCodeSystemCpt4="2.16.840.1.113883.6.12";
		///<summary>CPT-4</summary>
		private const string strCodeSystemNameCpt4="CPT-4";
		///<summary>OID: 2.16.840.1.113883.6.104</summary>
		private const string strCodeSystemIcd9="2.16.840.1.113883.6.104";
		///<summary>ICD9</summary>
		private const string strCodeSystemNameIcd9="ICD9";
		///<summary>OID: 2.16.840.1.113883.6.4</summary>
		private const string strCodeSystemIcd10="2.16.840.1.113883.6.4";
		///<summary>ICD10</summary>
		private const string strCodeSystemNameIcd10="ICD10";
		///<summary>OID: 2.16.840.1.113883.6.101</summary>
		private const string strCodeSystemNucc="2.16.840.1.113883.6.101";
		///<summary>NUCC</summary>
		private const string strCodeSystemNameNucc="NUCC";
		///<summary>OID: 2.16.840.1.113883.4.9</summary>
		private const string strCodeSystemUnii="2.16.840.1.113883.4.9";
		///<summary>UNII</summary>
		private const string strCodeSystemNameUnii="UNII";
		///<summary>OID: 2.16.840.1.113883.6.13</summary>
		private const string strCodeSystemCdt="2.16.840.1.113883.6.13";
		///<summary>CDT codes (ADA codes).</summary>
		private const string strCodeSystemNameCdt="cdt-ADAcodes";

		///<summary>Set each time GenerateCCD() is called. Used by helper functions to avoid sending the patient as a parameter to each helper function.</summary>
		private Patient _patOutCcd=null;
		///<summary>Set each time ValidateAll and ValidateAllergy is called.</summary>
		private static List<Allergy> _listAllergiesFiltered;
		///<summary>The definitions of _listAllergiesFiltered, without those that are gone.</summary>
		private static List<AllergyDef> _listAllergyDefsFiltered;
		///<summary>Set each time ValidateAll and ValidateEncounter is called.</summary>
		private static List<Encounter> _listEncountersFiltered;
		///<summary>Set each time ValidateAll and ValidateFunctionalStatus is called.</summary>
		private static List<Disease> _listProblemsFuncFiltered;
		///<summary>Set each time ValidateAll and ValidateImmunization is called.</summary>
		private static List<VaccinePat> _listVaccinePatsFiltered;
		///<summary>Set each time ValidateAll and ValidateMedication is called.</summary>
		private static List<MedicationPat> _listMedPatsFiltered;
		///<summary>Set each time ValidateAll and ValidatePlanOfCare is called.</summary>
		private static List<EhrCarePlan> _listEhrCarePlansFiltered;
		///<summary>Set each time ValidateAll and ValidateProblem is called.</summary>
		private static List<Disease> _listProblemsFiltered;
		///<summary>Of the patient whose document is made.</summary>
		private static PatientsOwnWords _patientsOwnWords;
		///<summary>Set each time ValidateAll and ValidateProcedure is called.</summary>
		private static List<Procedure> _listProcsFiltered;
		///<summary>Set each time ValidateAll and ValidateLabResult is called.</summary>
		private static List<EhrLabResult> _listLabResultFiltered;
		///<summary>Set each time ValidateAll and ValidateSocialHistory is called.</summary>
		private static List<EhrMeasureEvent> _listEhrMeasureEventsFiltered;
		///<summary>Set each time ValidateAll and ValidateVitalSign is called.</summary>
		private static List<Vitalsign> _listVitalSignsFiltered;
		///<summary>Instantiated each time GenerateCCD() is called. Used by helper functions to avoid sending the writer as a parameter to each helper function.</summary>
		private XmlWriter _w=null;
		///<summary>Instantiated each time GenerateCCD() is called. Used to generate unique "id" element "root" attribute identifiers. The Ids in this list are random alpha-numeric and 32 characters in length.</summary>
		private HashSet<string> _hashCcdIds;
		///<summary>Instantiated each time GenerateCCD() is called. Used to generate unique "id" element "root" attribute identifiers. The Ids in this list are random GUIDs which are 36 characters in length.</summary>
		private HashSet<string> _hashCcdGuids;
		///<summary>Read when the first number with a unit is written.</summary>
		private HashSet<string> _hashSetUcumCodes;

		#region Private Constructor

		///<summary>Constructor is private to limit instantiation to internal use only. All access to this class is static, however, there are private member variables which are used by each instance for ease of access.</summary>
		private EhrCCD() { }

		#endregion

		#region CCD Creation

		///<summary>Generates a Clinical Summary XML document with an appropriate referral string.  Sections can be included/excluded.  Output is for the date specified, but only applied to specific sections.  Throws an exception if validation fails.</summary>
		public static string GenerateClinicalSummary(Patient pat,bool hasAllergy,bool hasEncounter,bool hasFunctionalStatus,bool hasImmunization,bool hasMedication,bool hasPlanOfCare,bool hasProblem,bool hasProcedure,bool hasReferral,bool hasResult,bool hasSocialHistory,bool hasVitalSign,string instructions,DateTime date,out string warnings) {
			string referralReason="Summary of previous appointment requested.";
			EhrCCD ccd=new EhrCCD();
			return ccd.GenerateCCD(pat,referralReason,hasAllergy,hasEncounter,hasFunctionalStatus,hasImmunization,hasMedication,hasPlanOfCare,hasProblem,hasProcedure,hasReferral,hasResult,hasSocialHistory,hasVitalSign,instructions,date,out warnings);
		}

		///<summary>Generates a Summary of Care XML document with an appropriate referral string. Throws an exception if validation fails.</summary>
		public static string GenerateSummaryOfCare(Patient pat,out string warnings,bool canValidate=true) {
			string referralReason="Transfer of care to another provider.";
			return GenerateCCD(pat,referralReason,out warnings,canValidate:canValidate);
		}

		///<summary>Generates an Electronic Copy XML document with an appropriate referral string. Throws an exception if validation fails.</summary>
		public static string GenerateElectronicCopy(Patient pat,out string warnings) {
			string referralReason="Patient requested a copy of medical records.";
			return GenerateCCD(pat,referralReason,out warnings);
		}

		///<summary>Generates a Patient Export XML document with an appropriate referral string. Throws an exception if validation fails.</summary>
		public static string GeneratePatientExport(Patient pat,out string warnings) {
			string referralReason="Patient requested export.";
			return GenerateCCD(pat,referralReason,out warnings);
		}

		///<summary>Throws an exception if validation fails.</summary>
		private static string GenerateCCD(Patient pat,string referralReason,out string warnings,bool canValidate=true) {
			EhrCCD ccd=new EhrCCD();
			return ccd.GenerateCCD(pat,referralReason,true,true,true,true,true,true,true,true,true,true,true,true,null,DateTime.MinValue,out warnings,canValidate:canValidate);
		}

		///<summary>Throws an exception if validation fails.</summary>
		private string GenerateCCD(Patient pat,string referralReason,bool hasAllergy,bool hasEncounter,bool hasFunctionalStatus,bool hasImmunization,bool hasMedication,
			bool hasPlanOfCare,bool hasProblem,bool hasProcedure,bool hasReferral,bool hasResult,bool hasSocialHistory,bool hasVitalSign,string instructions,
			DateTime date,out string warnings,bool canValidate=true) 
		{
			using IDisposable disposableCodes=Api.SetupLists.CodeSystemReads.Remember();//READS-CLINICAL
			_patientsOwnWords=new PatientsOwnWords(pat.PatNum);
			Medications.RefreshCache();
			pat=OpenPmsDentalBusiness.Api.PatientsArea.PatientRows.WithHiddenValues(pat,OpenPmsDentalBusiness.Api.PatientsArea.HiddenValuesFor.SummaryOfCare);
			string strErrors="";
			List<string> listWarnings=new List<string>();
			if(canValidate) {
				strErrors=ValidateAll(pat,date,listWarnings);
			}
			else {
				if(pat==null) {
					pat=new Patient();
					pat.Gender=PatientGender.Unknown;
				}
				//pat.PatNum
				if(string.IsNullOrWhiteSpace(pat.SSN)) {
					pat.SSN="";
				}
				if(string.IsNullOrWhiteSpace(pat.Address)) {
					pat.Address="";
				}
				if(string.IsNullOrWhiteSpace(pat.Address2)) {
					pat.Address2="";
				}
				if(string.IsNullOrWhiteSpace(pat.City)) {
					pat.City="";
				}
				if(string.IsNullOrWhiteSpace(pat.State)) {
					pat.State="";
				}
				if(string.IsNullOrWhiteSpace(pat.WirelessPhone)) {
					pat.WirelessPhone="";
				}
				if(string.IsNullOrWhiteSpace(pat.HmPhone)) {
					pat.HmPhone="";
				}
				if(string.IsNullOrWhiteSpace(pat.WkPhone)) {
					pat.WkPhone="";
				}
				if(string.IsNullOrWhiteSpace(pat.FName)) {
					pat.FName="";
				}
				if(string.IsNullOrWhiteSpace(pat.MiddleI)) {
					pat.MiddleI="";
				}
				if(string.IsNullOrWhiteSpace(pat.LName)) {
					pat.LName="";
				}
				if(string.IsNullOrWhiteSpace(pat.Title)) {
					pat.Title="";
				}
				if(string.IsNullOrWhiteSpace(pat.Language)) {
					pat.Language="";
				}
				//Gender
				//Birthdate
				//Position
			}
			warnings=string.Join("\r\n",listWarnings.Distinct());
			if(strErrors!="") {
				throw new ApplicationException(strErrors);
			}
			_patOutCcd=pat;
			_hashCcdIds=new HashSet<string>();//The IDs only need to be unique within each CCD document.
			_hashCcdGuids=new HashSet<string>();//The UUIDs only need to be unique within each CCD document.
			XmlWriterSettings xmlSettings=new XmlWriterSettings();
			xmlSettings.Encoding=Encoding.UTF8;
			xmlSettings.OmitXmlDeclaration=true;
			xmlSettings.Indent=true;
			xmlSettings.IndentChars="   ";
			StringBuilder strBuilder=new StringBuilder();
			using(_w=XmlWriter.Create(strBuilder,xmlSettings)) {
				#region ClinicalDocument
				_w.WriteRaw("<?xml version=\"1.0\" encoding=\"UTF-8\"?>\r\n");
				_w.WriteProcessingInstruction("xml-stylesheet","type=\"text/xsl\" href=\"ccd.xsl\"");
				_w.WriteWhitespace("\r\n");
				_w.WriteStartElement("ClinicalDocument","urn:hl7-org:v3");
				_w.WriteAttributeString("xmlns","xsi",null,"http://www.w3.org/2001/XMLSchema-instance");
				_w.WriteAttributeString("xsi","noNamespaceSchemaLocation",null,"Registry_Payment.xsd");
				_w.WriteAttributeString("xsi","schemaLocation",null,"urn:hl7-org:v3 http://xreg2.nist.gov:8080/hitspValidation/schema/cdar2c32/infrastructure/cda/C32_CDA.xsd");
				#region US Realm Header - page 44
				StartAndEnd("realmCode","code","US");
				StartAndEnd("typeId","root","2.16.840.1.113883.1.3","extension","POCD_HD000040");//template id to assert use of the CCD standard
				_w.WriteComment("US General Header Template");
				TemplateId("2.16.840.1.113883.10.20.22.1.1");
				_w.WriteComment("Conforms to CCD requirements");
				TemplateId("2.16.840.1.113883.10.20.22.1.2");
				Guid();
				StartAndEnd("code","code","34133-9","codeSystemName",strCodeSystemNameLoinc,"codeSystem",strCodeSystemLoinc,"displayName","Summarization of Episode Note");
				_w.WriteElementString("title","Continuity of Care Document");
				TimeElement("effectiveTime",DateTime.Now);
				StartAndEnd("confidentialityCode","code","N","codeSystem","2.16.840.1.113883.5.25");//Fixed value.  Confidentiality Code System.  Codes: N=(Normal), R=(Restricted),V=(Very Restricted)
				StartAndEnd("languageCode","code","en-US");
				#region recordTarget--------------------------------------------------------------------------------------------------------------------------
				Start("recordTarget");
				Start("patientRole");
				string patientOid=GetPatientOid();
				if(patientOid=="") {//The number alone says nothing outside the practice, and a root made up here would make the patient another one in each document. The warnings say so.
					StartAndEnd("id","nullFlavor","UNK");
				}
				else {
					StartAndEnd("id","extension",pat.PatNum.ToString(),"root",patientOid);
				}
				if(pat.SSN.Length==9) {
					StartAndEnd("id","extension",pat.SSN,"root","2.16.840.1.113883.4.1");//TODO: We might need to assign a global GUID for each office so that the patient can be uniquely identified anywhere in the world.
				}
				AddressUnitedStates(pat.Address,pat.Address2,pat.City,pat.State);//Validated
				if(pat.WirelessPhone.Trim()!="") {//There is at least one phone, due to validation.
					StartAndEnd("telecom","use","HP","value","tel:"+pat.WirelessPhone.Trim());
				}
				else if(pat.HmPhone.Trim()!="") {
					StartAndEnd("telecom","use","HP","value","tel:"+pat.HmPhone.Trim());
				}
				else if(pat.WkPhone.Trim()!="") {
					StartAndEnd("telecom","use","HP","value","tel:"+pat.WkPhone.Trim());
				}
				Start("patient");
				#region Patient Name - page 77
				Start("name","use","L");
				_w.WriteElementString("given",pat.FName.Trim());//Validated
				if(pat.MiddleI!="") {
					_w.WriteElementString("given",pat.MiddleI.Trim());
				}
				_w.WriteElementString("family",pat.LName.Trim());//Validated
				if(pat.Title!="") {
					Start("suffix","qualifier","TITLE");
					_w.WriteString(pat.Title);
					End("suffix");
				}
				End("name");
				#endregion Patinet Name
				#region Patient Gender - page 52
				string strGender="UN";//Undifferentiated
				if(pat.Gender==PatientGender.Female) {
					strGender="F";
				}
				else if(pat.Gender==PatientGender.Male) {
					strGender="M";
				}
				#endregion Patient Gender
				StartAndEnd("administrativeGenderCode","code",strGender,"codeSystem","2.16.840.1.113883.5.1");//Will always be present, because there are only 3 options and the user is forced to make a choice in the UI.
				DateElement("birthTime",pat.Birthdate);//Validated
				if(pat.Position==PatientPosition.Divorced) {
					StartAndEnd("maritalStatusCode","code","D","displayName","Divorced","codeSystem","2.16.840.1.113883.5.2","codeSystemName","MaritalStatusCode");
				}
				else if(pat.Position==PatientPosition.Married) {
					StartAndEnd("maritalStatusCode","code","M","displayName","Married","codeSystem","2.16.840.1.113883.5.2","codeSystemName","MaritalStatusCode");
				}
				else if(pat.Position==PatientPosition.Widowed) {
					StartAndEnd("maritalStatusCode","code","W","displayName","Widowed","codeSystem","2.16.840.1.113883.5.2","codeSystemName","MaritalStatusCode");
				}
				else {//Single and child
					StartAndEnd("maritalStatusCode","code","S","displayName","Never Married","codeSystem","2.16.840.1.113883.5.2","codeSystemName","MaritalStatusCode");
				}
				List<PatientRace> listPatientRaces=PatientRaces.GetForPatient(pat.PatNum);
				PatientRace patRace=listPatientRaces.FirstOrDefault(x => !x.IsEthnicity) ?? new PatientRace(pat.PatNum,PatientRace.DECLINE_SPECIFY_RACE_CODE);
				if(patRace.CdcrecCode!=PatientRace.DECLINE_SPECIFY_RACE_CODE) {//The patient did not decline to specify.
					StartAndEnd("raceCode","code",patRace.CdcrecCode,"displayName",patRace.Description,"codeSystem","2.16.840.1.113883.6.238","codeSystemName","Race &amp; Ethnicity - CDC");					
				}
				bool isEthnicitySpecified=listPatientRaces.Any(x => x.IsEthnicity && x.CdcrecCode!=PatientRace.DECLINE_SPECIFY_ETHNICITY_CODE);
				if(isEthnicitySpecified) {
					bool isHispanicOrLatino=listPatientRaces.Any(x => x.IsEthnicity && x.CdcrecCode!=PatientRace.DECLINE_SPECIFY_ETHNICITY_CODE 
						&& x.CdcrecCode!="2186-5");//Cdcrec code for Not Hispanic
					if(isHispanicOrLatino) {
						StartAndEnd("ethnicGroupCode","code","2135-2","displayName","Hispanic or Latino","codeSystem","2.16.840.1.113883.6.238","codeSystemName","Race &amp; Ethnicity - CDC");
					}
					else {//Not hispanic
						StartAndEnd("ethnicGroupCode","code","2186-5","displayName","Not Hispanic or Latino","codeSystem","2.16.840.1.113883.6.238","codeSystemName","Race &amp; Ethnicity - CDC");
					}
				}
				if(_patOutCcd.Language.Trim().Length==3) {
					//This segment is optional, but we added it because it seems to be important to Drummond.
					//We can only allow 3 letter ISO-3 codes. It is possible that the user manually typed something which is 3 characters and is not an ISO code,
					//but we will enhance for that situation later. This should catch 98% of all situations for now.					
					Start("languageCommunication");
					StartAndEnd("languageCode","code",pat.Language.Trim().ToLower());
					End("languageCommunication");
				}
				End("patient");
				End("patientRole");
				End("recordTarget");
				#endregion recordTarget
				#region author--------------------------------------------------------------------------------------------------------------------------------
				//The author element represents the creator of the clinical document.  The author may be a device, or a person.  Section 2.1.2, page 65
				//pat.PrivProv cannot be zero, because of validation below.
				Provider provAuthor=GetCleanProvider(pat.PriProv,canValidate);//Uses primary provider, the primary provider cannot have the IsNotPerson set to true so they must have a first name.
				Start("author");
				TimeElement("time",DateTime.Now);
				Start("assignedAuthor");
				NpiId(provAuthor.NationalProvID,isRootFirst:false);//Validated NPI
				StartAndEnd("code","code",GetTaxonomy(provAuthor),"codeSystem",strCodeSystemNucc,"codeSystemName",strCodeSystemNameNucc);
				AddressUnitedStates(PrefC.GetString(PrefName.PracticeAddress),PrefC.GetString(PrefName.PracticeAddress2),PrefC.GetString(PrefName.PracticeCity),PrefC.GetString(PrefName.PracticeST));//Validated
				string strPracticePhone=PrefC.GetString(PrefName.PracticePhone);//Validated
				strPracticePhone=TelephoneNumbers.ReFormat(strPracticePhone);
				StartAndEnd("telecom","use","WP","value","tel:"+strPracticePhone);//Validated
				Start("assignedPerson");
				Start("name");
				_w.WriteElementString("given",provAuthor.FName.Trim());//Validated
				_w.WriteElementString("family",provAuthor.LName.Trim());//Validated
				End("name");
				End("assignedPerson");
				End("assignedAuthor");
				End("author");
				#endregion author
				#region custodian-----------------------------------------------------------------------------------------------------------------------------
				//"Represents the organization in charge of maintaining the document." Section 2.1.5, page 72
				//The custodian is the steward that is entrusted with the care of the document. Every CDA document has exactly one custodian.
				Provider provCustodian=GetCleanProvider(PrefC.GetLong(PrefName.PracticeDefaultProv),canValidate);
				Start("custodian");
				Start("assignedCustodian");
				Start("representedCustodianOrganization");
				NpiId(provCustodian.NationalProvID,isRootFirst:false);//Validated NPI
				string custodianTitle=PrefC.GetString(PrefName.PracticeTitle);
				string custodianAddress=PrefC.GetString(PrefName.PracticeAddress);//Validated
				string custodianAddress2=PrefC.GetString(PrefName.PracticeAddress2);//Validated
				string custodianCity=PrefC.GetString(PrefName.PracticeCity);//Validated
				string custodianState=PrefC.GetString(PrefName.PracticeST);//Validated
				string custodianPhone=strPracticePhone;
				if(PrefC.HasClinicsEnabled && _patOutCcd.ClinicNum!=0) {
					Clinic clinicCustodian=Clinics.GetClinic(_patOutCcd.ClinicNum);
					custodianTitle=clinicCustodian.Description;
					custodianAddress=clinicCustodian.Address;//Validated
					custodianAddress2=clinicCustodian.Address2;//Validated
					custodianCity=clinicCustodian.City;//Validated
					custodianState=clinicCustodian.State;//Validated
					custodianPhone=clinicCustodian.Phone;//Validated
				}
				_w.WriteElementString("name",custodianTitle);//Validated
				StartAndEnd("telecom","use","WP","value","tel:"+custodianPhone);//Validated
				AddressUnitedStates(custodianAddress,custodianAddress2,custodianCity,custodianState);//Validated
				End("representedCustodianOrganization");
				End("assignedCustodian");
				End("custodian");
				#endregion custodian
				#region legalAuthenticator--------------------------------------------------------------------------------------------------------------------
				//This element identifies the single person legally responsible for the document and must be present if the document has been legally authenticated.
				Provider provLegal=GetCleanProvider(PrefC.GetLong(PrefName.PracticeDefaultProv),canValidate);			
				if(!provLegal.IsNotPerson) {
					Start("legalAuthenticator");
					TimeElement("time",DateTime.Now);
					StartAndEnd("signatureCode","code","S");
					Start("assignedEntity");
					if(pat.PriProv>0) {
						provLegal=Providers.GetProv(pat.PriProv);
					}
					NpiId(provLegal.NationalProvID,isRootFirst:true);//Validated NPI
					string legalAuthAddress=PrefC.GetString(PrefName.PracticeAddress);//Validated
					string legalAuthAddress2=PrefC.GetString(PrefName.PracticeAddress2);//Validated
					string legalAuthCity=PrefC.GetString(PrefName.PracticeCity);//Validated
					string legalAuthState=PrefC.GetString(PrefName.PracticeST);//Validated
					string legalAuthPhone=strPracticePhone;
					if(PrefC.HasClinicsEnabled && _patOutCcd.ClinicNum!=0) {
						Clinic clinicAuth=Clinics.GetClinic(_patOutCcd.ClinicNum);
						legalAuthAddress=clinicAuth.Address;//Validated
						legalAuthAddress2=clinicAuth.Address2;//Validated
						legalAuthCity=clinicAuth.City;//Validated
						legalAuthState=clinicAuth.State;//Validated
						legalAuthPhone=clinicAuth.Phone;//Validated
					}
					AddressUnitedStates(legalAuthAddress,legalAuthAddress2,legalAuthCity,legalAuthState);//Validated
					StartAndEnd("telecom","use","WP","value","tel:"+legalAuthPhone);//Validated
					Start("assignedPerson");
					Start("name");
					_w.WriteElementString("given",provLegal.FName.Trim());//Validated
					_w.WriteElementString("family",provLegal.LName.Trim());//Validated
					End("name");
					End("assignedPerson");
					End("assignedEntity");
					End("legalAuthenticator");
				}
				#endregion legalAuthenticator
				#region documentationOf-----------------------------------------------------------------------------------------------------------------------
				Start("documentationOf","typeCode","DOC");
				Start("serviceEvent","classCode","PCPR");
				Start("effectiveTime");
				TimeElement("low",DateTime.Now);
				TimeElement("high",DateTime.Now);
				End("effectiveTime");
				Provider provPri=GetCleanProvider(_patOutCcd.PriProv,canValidate);//Cannot be zero, because of validation below.
				if(!provPri.IsNotPerson) {
					Start("performer","typeCode","PRF");
					Start("assignedEntity");
					if(provPri==null) {
						provPri=Providers.GetProv(PrefC.GetLong(PrefName.PracticeDefaultProv));
					}
					NpiId(provPri.NationalProvID,isRootFirst:true);//Validated NPI
					AddressUnitedStates(PrefC.GetString(PrefName.PracticeAddress),PrefC.GetString(PrefName.PracticeAddress2),PrefC.GetString(PrefName.PracticeCity),PrefC.GetString(PrefName.PracticeST));//Validated
					StartAndEnd("telecom","use","WP","value","tel:"+strPracticePhone);//Validated
					Start("assignedPerson");
					Start("name");
					_w.WriteElementString("given",provPri.FName.Trim());//Validated
					_w.WriteElementString("family",provPri.LName.Trim());//Validated
					End("name");
					End("assignedPerson");
					End("assignedEntity");
					End("performer");
				}
				End("serviceEvent");
				End("documentationOf");
				#endregion documentationOf
				#endregion US Realm Header
				#region Body - The required and optional sections within the body of a CCD are documented starting on page 83.
				_w.WriteComment(@"
=====================================================================================================
Body
=====================================================================================================");
				Start("component");
				Start("structuredBody");
				if(!canValidate) {
					List<string> listIgnoredWarnings=new List<string>();//We only care about errors in this context.
					//Skip ones that have validation errors. Set bool to false to skip.
					if(!string.IsNullOrWhiteSpace(ValidateAllergy(pat,listIgnoredWarnings))) {
						hasAllergy=false;
					}
					if(!string.IsNullOrWhiteSpace(ValidateEncounter(pat,date,listIgnoredWarnings))) {
						hasEncounter=false;
					}
					if(!string.IsNullOrWhiteSpace(ValidateFunctionalStatus(pat,listIgnoredWarnings))) {
						hasFunctionalStatus=false;
					}
					if(!string.IsNullOrWhiteSpace(ValidateImmunization(pat,listIgnoredWarnings))) {
						hasImmunization=false;
					}
					//Instructions
					if(!string.IsNullOrWhiteSpace(ValidateMedication(pat,listIgnoredWarnings))) {
						hasMedication=false;
					}
					if(!string.IsNullOrWhiteSpace(ValidatePlanOfCare(pat,date,listIgnoredWarnings))) {
						hasPlanOfCare=false;
					}
					if(!string.IsNullOrWhiteSpace(ValidateProblem(pat,listIgnoredWarnings))) {
						hasProblem=false;
					}
					if(!string.IsNullOrWhiteSpace(ValidateProcedure(pat,date,listIgnoredWarnings))) {
						hasProcedure=false;
					}
					//Reason for Referral
					if(!string.IsNullOrWhiteSpace(ValidateLabResults(pat,listIgnoredWarnings))) {
						hasResult=false;
					}
					if(!string.IsNullOrWhiteSpace(ValidateSocialHistory(pat,listIgnoredWarnings))) {
						hasSocialHistory=false;
					}
					if(!string.IsNullOrWhiteSpace(ValidateVitalsSign(pat,date))) {
						hasVitalSign=false;
					}
				}
				GenerateCcdSectionAllergies(hasAllergy);
				GenerateCcdSectionEncounters(hasEncounter);
				GenerateCcdSectionFunctionalStatus(hasFunctionalStatus);
				GenerateCcdSectionImmunizations(hasImmunization);
				GenerateCcdSectionInstructions(instructions);
				GenerateCcdSectionMedications(hasMedication);
				GenerateCcdSectionPlanOfCare(hasPlanOfCare);
				GenerateCcdSectionProblems(hasProblem);
				GenerateCcdSectionProcedures(hasProcedure);
				GenerateCcdSectionReasonForReferral(hasReferral,referralReason);
				GenerateCcdSectionResults(hasResult);//Lab Results
				GenerateCcdSectionSocialHistory(hasSocialHistory);
				GenerateCcdSectionVitalSigns(hasVitalSign);
				End("structuredBody");
				End("component");
				#endregion Body
				End("ClinicalDocument");
				#endregion ClinicalDocument
			}
			if(Api.SecurityArea.AuditTrailLines.IsOn()) {//READS-SETUP: without the line nothing leaves the program
				Api.SecurityArea.AuditTrailLines.EnterBefore(new Api.ApiAuditLine { Kind="CcdCreated",PatNum=pat.PatNum });
			}
			else {
				SecurityLogs.MakeLogEntry(EnumPermType.Copy,pat.PatNum,"CCD generated");			//Create audit log entry.
			}
			return strBuilder.ToString();
		}

		///<summary>Returns a provider with missing fields if validation is disabled.</summary>
		private Provider GetCleanProvider(long provNum,bool canValidate) {
			Provider provider=Providers.GetProv(provNum);
			if(canValidate) {
				return provider;
			}
			if(provider==null) {
				provider=new Provider();
			}
			//IsNotPerson
			if(string.IsNullOrWhiteSpace(provider.NationalProvID)) {
				provider.NationalProvID="";
			}
			if(string.IsNullOrWhiteSpace(provider.FName)) {
				provider.FName="";
			}
			if(string.IsNullOrWhiteSpace(provider.LName)) {
				provider.LName="";
			}
			return provider;
		}

		///<summary>Helper for GenerateCCD() and GenerateCcdSectionEncounters(). Exactly the same taxonomy codes used for X12 in eclaims.</summary>
		public static string GetTaxonomy(Provider provider) {
			if(provider.TaxonomyCodeOverride!="") {
				return provider.TaxonomyCodeOverride;
			}
			string spec="1223G0001X";//general
			Def provSpec=Defs.GetDef(DefCat.ProviderSpecialties,provider.Specialty);
			if(provSpec==null) {
				return spec;
			}
			switch(provSpec.ItemName) {
				case "General": spec="1223G0001X"; break;
				case "Hygienist": spec="124Q00000X"; break;
				case "PublicHealth": spec="1223D0001X"; break;
				case "Endodontics": spec="1223E0200X"; break;
				case "Pathology": spec="1223P0106X"; break;
				case "Radiology": spec="1223X0008X"; break;
				case "Surgery": spec="1223S0112X"; break;
				case "Ortho": spec="1223X0400X"; break;
				case "Pediatric": spec="1223P0221X"; break;
				case "Perio": spec="1223P0300X"; break;
				case "Prosth": spec="1223P0700X"; break;
				case "Denturist": spec="122400000X"; break;
				case "Assistant": spec="126800000X"; break;
				case "LabTech": spec="126900000X"; break;
			}
			return spec;
		}

		///<summary>Helper for GenerateCCD().</summary>
		private void GenerateCcdSectionAllergies(bool hasAllergy) {
			_w.WriteComment(@"
=====================================================================================================
Allergies
=====================================================================================================");
			AllergyDef allergyDef;
			List<Allergy> listAllergiesFiltered=new List<Allergy>();
			if(!hasAllergy) {
				listAllergiesFiltered=new List<Allergy>();
			}
			else {
				listAllergiesFiltered=_listAllergiesFiltered;
			}
			Start("component");
			Start("section");
			TemplateId("2.16.840.1.113883.10.20.22.2.6.1");//page 230 Allergy template with required entries.
			_w.WriteComment("Allergies section template");
			StartAndEnd("code","code","48765-2","codeSystem",strCodeSystemLoinc,"codeSystemName",strCodeSystemNameLoinc,"displayName","Allergies");
			_w.WriteElementString("title","Allergies and Adverse Reactions");
			Start("text");//The following text will be parsed as html with a style sheet to be human readable.
			if(listAllergiesFiltered.Count>0 && hasAllergy) {
				Start("table","width","100%","border","1");
				Start("thead");
				Start("tr");
				_w.WriteElementString("th","Substance");
				_w.WriteElementString("th","Reaction");
				_w.WriteElementString("th","Allergy Type");
				_w.WriteElementString("th","Status");
				End("tr");
				End("thead");
				Start("tbody");
				for(int i=0;i<listAllergiesFiltered.Count;i++) {
					Allergy allergy=listAllergiesFiltered[i];
					allergyDef=GetAllergyDef(allergy);
					Start("tr");
					_w.WriteElementString("td",GetSubstance(allergyDef));
					_w.WriteElementString("td",allergy.Reaction);
					_w.WriteElementString("td",AllergyDefs.GetSnomedAllergyDesc(allergyDef.SnomedType));
					_w.WriteElementString("td",allergy.StatusIsActive?"Active":"Inactive");
					End("tr");
				}
				End("tbody");
				End("table");
			}
			else {
				_w.WriteString(GetTextEmpty(hasAllergy));
			}
			End("text");
			if(listAllergiesFiltered.Count==0) {//At least one entry is required: one that says that there is no information.
				string nullFlavor=hasAllergy ? "NI" : NOT_INCLUDED;
				Start("entry","typeCode","DRIV");
				Start("act","classCode","ACT","moodCode","EVN","nullFlavor",nullFlavor);
				TemplateId("2.16.840.1.113883.10.20.22.4.30");//Allergy Problem Act template
				StartAndEnd("id","nullFlavor",nullFlavor);
				StartAndEnd("code","code","48765-2","codeSystem",strCodeSystemLoinc,"codeSystemName",strCodeSystemNameLoinc,"displayName","Allergies and adverse reactions");
				StartAndEnd("statusCode","code","completed");
				IntervalNoInformation(hasAllergy,hasHigh:true);
				Start("entryRelationship","typeCode","SUBJ");
				Start("observation","classCode","OBS","moodCode","EVN","nullFlavor",nullFlavor);
				TemplateId("2.16.840.1.113883.10.20.22.4.7");//Allergy Observation template
				StartAndEnd("id","nullFlavor",nullFlavor);
				StartAndEnd("code","code","ASSERTION","codeSystem","2.16.840.1.113883.5.4");
				StartAndEnd("statusCode","code","completed");
				StartAndEnd("effectiveTime","nullFlavor",hasAllergy ? "UNK" : NOT_INCLUDED);
				Start("value");
				_w.WriteAttributeString("xsi","type",null,"CD");
				Attribs("code","420134006","displayName","Adverse reaction","codeSystem",strCodeSystemSnomed,"codeSystemName",strCodeSystemNameSnomed);
				End("value");
				Start("participant","typeCode","CSM");
				Start("participantRole","classCode","MANU");
				Start("playingEntity","classCode","MMAT");
				StartAndEnd("code","nullFlavor",nullFlavor);
				End("playingEntity");
				End("participantRole");
				End("participant");
				End("observation");
				End("entryRelationship");
				End("act");
				End("entry");
			}
			for(int i=0;i<listAllergiesFiltered.Count;i++) {
				Allergy allergy=listAllergiesFiltered[i];
				allergyDef=GetAllergyDef(allergy);
				string allergyType="";
				string allergyTypeName="";
				#region Allergy Type
				if(allergyDef.SnomedType==SnomedAllergy.AdverseReactionsToDrug) {
					allergyType="419511003";
					allergyTypeName="Propensity to adverse reaction to drug";
				}
				else if(allergyDef.SnomedType==SnomedAllergy.AdverseReactionsToFood) {
					allergyType="418471000";
					allergyTypeName="Propensity to adverse reaction to food";
				}
				else if(allergyDef.SnomedType==SnomedAllergy.AdverseReactionsToSubstance) {
					allergyType="418038007";
					allergyTypeName="Propensity to adverse reaction to substance";
				}
				else if(allergyDef.SnomedType==SnomedAllergy.AllergyToSubstance) {
					allergyType="419199007";
					allergyTypeName="Allergy to substance";
				}
				else if(allergyDef.SnomedType==SnomedAllergy.DrugAllergy) {
					allergyType="416098002";
					allergyTypeName="Drug allergy";
				}
				else if(allergyDef.SnomedType==SnomedAllergy.DrugIntolerance) {
					allergyType="59037007";
					allergyTypeName="Drug intolerance";
				}
				else if(allergyDef.SnomedType==SnomedAllergy.FoodAllergy) {
					allergyType="414285001";
					allergyTypeName="Food allergy";
				}
				else if(allergyDef.SnomedType==SnomedAllergy.FoodIntolerance) {
					allergyType="235719002";
					allergyTypeName="Food intolerance";
				}
				else {//AdverseReactions, and an allergy whose type nobody chose: the general code.
					allergyType="420134006";
					allergyTypeName="Adverse reaction";
				}
				#endregion
				Start("entry","typeCode","DRIV");
				Start("act","classCode","ACT","moodCode","EVN");
				TemplateId("2.16.840.1.113883.10.20.22.4.30");//Allergy Problem Act template
				Guid();
				StartAndEnd("code","code","48765-2","codeSystem",strCodeSystemLoinc,"codeSystemName",strCodeSystemNameLoinc,"displayName","Allergies and adverse reactions");
				//statusCode values allowed: active, suspended, aborted, completed.
				if(allergy.StatusIsActive) {
					StartAndEnd("statusCode","code","active");
				}
				else {
					StartAndEnd("statusCode","code","completed");
				}
				Start("effectiveTime");//When it was written down as active, or as inactive. Without a high it goes on.
				if(allergy.StatusIsActive) {
					DateElement("low",allergy.DateTStamp);
				}
				else {
					StartAndEnd("low","nullFlavor","UNK");
					DateElement("high",allergy.DateTStamp);
				}
				End("effectiveTime");
				Start("entryRelationship","typeCode","SUBJ");
				Start("observation","classCode","OBS","moodCode","EVN");
				_w.WriteComment("Allergy Observation template");
				TemplateId("2.16.840.1.113883.10.20.22.4.7");
				Guid();
				StartAndEnd("code","code","ASSERTION","codeSystem","2.16.840.1.113883.5.4");//Fixed Value
				StartAndEnd("statusCode","code","completed");//fixed value (required)
				if(allergy.DateAdverseReaction.Year<1880 && allergy.StatusIsActive) {
					StartAndEnd("effectiveTime","nullFlavor","UNK");//DateTStamp is not the date the allergy became active.
				}
				else {
					Start("effectiveTime");
					DateElement("low",allergy.DateAdverseReaction);
					if(!allergy.StatusIsActive) {
						StartAndEnd("high","nullFlavor","UNK");//It has ended. The chart does not say when.
					}
					End("effectiveTime");
				}
				Start("value");
				_w.WriteAttributeString("xsi","type",null,"CD");
				Attribs("code",allergyType,"displayName",allergyTypeName,"codeSystem",strCodeSystemSnomed,"codeSystemName",strCodeSystemNameSnomed);
				End("value");
				Start("participant","typeCode","CSM");
				Start("participantRole","classCode","MANU");
				Start("playingEntity","classCode","MMAT");
				//pg. 331 item 9:
				//In an allergy to a specific medication the code SHALL be selected from the ValueSet 2.16.840.1.113883.3.88.12.80.16 Medication Brand Name (code system: RxNorm 2.16.840.1.113883.6.88); Example: 205734		RxNorm	Amoxicillin 25 MG/ML Oral Suspension [Amoxil]
				//Or the ValueSet 2.16.840.1.113883.3.88.12.80.17 Medication Clinical Drug (code system: RxNorm 2.16.840.1.113883.6.88). Example: 313850	RxNorm	Amoxicillin 40 MG/ML Oral Suspensionv 
				//In an allergy to a class of medications the code SHALL be selected from the ValueSet 2.16.840.1.113883.3.88.12.80.18 Medication Drug Class (code system: NDF-RT 2.16.840.1.113883.3.26.1.5). Example: 2-Propanol, Inhibitors
				//In an allergy to a food or other substance the code SHALL be selected from the ValueSet 2.16.840.1.113883.3.88.12.80.20 Ingredient Name (code system: Unique Ingredient Identifier (UNII) 2.16.840.1.113883.4.9). Example: Peanut, Red 40
				Medication medication=Medications.GetMedication(allergyDef.MedicationNum);//Null without one, or when its row is gone.
				if(GetRxCui(medication)!=0) {//Medication Brand Name or Medication Clinical Drug (RxNorm codes)
					string medName=string.IsNullOrWhiteSpace(medication.MedName) ? allergyDef.Description : medication.MedName;
					Start("code","code",medication.RxCui.ToString(),"displayName",medName,"codeSystem",strCodeSystemRxNorm,"codeSystemName",strCodeSystemNameRxNorm);
					if(!IsSameName(medName,allergyDef.Description)) {
						_w.WriteElementString("originalText",allergyDef.Description);
					}
					if(!string.IsNullOrWhiteSpace(allergyDef.UniiCode)) {
						StartAndEnd("translation","code",allergyDef.UniiCode,"displayName",allergyDef.Description,"codeSystem",strCodeSystemUnii,"codeSystemName",strCodeSystemNameUnii);
					}
					End("code");
				}
				else if(!string.IsNullOrWhiteSpace(allergyDef.UniiCode)) {//Unique Ingredient Identifier (UNII codes)
					StartAndEnd("code","code",allergyDef.UniiCode,"displayName",allergyDef.Description,"codeSystem",strCodeSystemUnii,"codeSystemName",strCodeSystemNameUnii);
				}
				else {//Without a code it goes by its name. The code system says that it is a medication.
					Start("code","nullFlavor","UNK");
					if(allergyDef.MedicationNum!=0) {
						Attribs("codeSystem",strCodeSystemRxNorm,"codeSystemName",strCodeSystemNameRxNorm);
					}
					_w.WriteElementString("originalText",GetSubstance(allergyDef));
					End("code");
				}
				//else if() {//Medication Drug Class (NDF-RT codes) //TODO: We need a UI box for this in allergy def.
				//Current work around is (per js on 10/02/2013):
				//If using eRx, search for a class such as NSAID.
				//If that's not an option, pick a common medication in that class such as Ibuprofen, and the eRx will automatically list cross-sensitivity and allergy warnings for any other related medication.
				//The allergy alerts built into OD do not have that rich database available.
				//If you are not using paper Rx from within OD, then you could enter the allergy however it makes sense, either NSAID or Ibuprofen.
				//If you are using paper Rx and you are trying to generate allergy warnings, then you also enter any specific medications that you might prescribe.
				//For example, you might enter an allergy for Vicoprofen.
				//}
				End("playingEntity");
				End("participantRole");
				End("participant");
				Start("entryRelationship","typeCode","SUBJ","inversionInd","true");
				Start("observation","classCode","OBS","moodCode","EVN");
				_w.WriteComment("Allergy Status Observation template");
				TemplateId("2.16.840.1.113883.10.20.22.4.28");
				StartAndEnd("code","code","33999-4","codeSystem",strCodeSystemLoinc,"codeSystemName",strCodeSystemNameLoinc,"displayName","Status");
				StartAndEnd("statusCode","code","completed");//fixed value (required)
				string status=allergy.StatusIsActive?"Active":"Inactive";
				if(status=="Active") {
					Start("value");
					_w.WriteAttributeString("xsi","type",null,"CE");
					Attribs("code","55561003","codeSystem",strCodeSystemSnomed,"displayName",status);
					End("value");
				}
				else {
					Start("value");
					_w.WriteAttributeString("xsi","type",null,"CE");
					Attribs("code","73425007","codeSystem",strCodeSystemSnomed,"displayName",status);
					End("value");
				}
				End("observation");
				End("entryRelationship");
				Start("entryRelationship","typeCode","MFST","inversionInd","true");//CONF:7907
				Start("observation","classCode","OBS","moodCode","EVN");
				_w.WriteComment("Reaction Observation template");
				TemplateId("2.16.840.1.113883.10.20.22.4.9");
				Guid();
				StartAndEnd("code","code","ASSERTION","codeSystem","2.16.840.1.113883.5.4");
				StartAndEnd("statusCode","code","completed");//fixed value (required)
				Start("effectiveTime");
				DateElement("low",allergy.DateAdverseReaction);
				End("effectiveTime");
				if(string.IsNullOrWhiteSpace(allergy.SnomedReaction)) {
					ValueNoCode("CD","UNK",allergy.Reaction);
				}
				else {
					Start("value");
					_w.WriteAttributeString("xsi","type",null,"CD");
					AttribsCode(allergy.SnomedReaction,strCodeSystemSnomed,"",string.IsNullOrWhiteSpace(allergy.Reaction) ? GetCodeDescription("SNOMEDCT",allergy.SnomedReaction) : allergy.Reaction);
					End("value");
				}
				End("observation");
				End("entryRelationship");
				End("observation");
				End("entryRelationship");
				End("act");
				End("entry");
			}
			End("section");
			End("component");
		}

		///<summary>Helper for GenerateCCD().</summary>
		private void GenerateCcdSectionEncounters(bool hasEncounter) {
			_w.WriteComment(@"
=====================================================================================================
Encounters
=====================================================================================================");
			List<Encounter> listEncountersFiltered;
			if(!hasEncounter) {
				listEncountersFiltered=new List<Encounter>();
			}
			else {
				listEncountersFiltered=_listEncountersFiltered;
			}
			Start("component");
			Start("section");
			TemplateId("2.16.840.1.113883.10.20.22.2.22.1");//Encounters section with coded entries required.
			_w.WriteComment("Encounters section template");//(Page 227)
			StartAndEnd("code","code","46240-8","codeSystem",strCodeSystemLoinc,"codeSystemName",strCodeSystemNameLoinc,"displayName","History of encounters");
			_w.WriteElementString("title","Encounters");
			Start("text");//The following text will be parsed as html with a style sheet to be human readable.
			if(listEncountersFiltered.Count>0 && hasEncounter) {
				Start("table","width","100%","border","1");
				Start("thead");
				Start("tr");
				_w.WriteElementString("th","Performer");
				_w.WriteElementString("th","Observation");
				_w.WriteElementString("th","Date");
				_w.WriteElementString("th","Notes");
				End("tr");
				End("thead");
				Start("tbody");
				for(int i=0;i<listEncountersFiltered.Count;i++) {
					Start("tr");
					Provider provider=Providers.GetProv(listEncountersFiltered[i].ProvNum);
					_w.WriteElementString("td",provider==null ? "" : provider.GetFormalName());//"" without one, or when its row is gone.
					_w.WriteElementString("td",GetCodeName(listEncountersFiltered[i].CodeSystem,listEncountersFiltered[i].CodeValue));
					if(listEncountersFiltered[i].DateEncounter.Year<1880) {
						_w.WriteElementString("td","");
					}
					else {
						DateText("td",listEncountersFiltered[i].DateEncounter);
					}
					_w.WriteElementString("td",listEncountersFiltered[i].Note);
					End("tr");
				}
				End("tbody");
				End("table");
			}
			else {
				_w.WriteString(GetTextNone(hasEncounter));
			}
			End("text");
			if(!hasEncounter) {
				GenerateCcdEntryNotIncluded("encounter","ENC","2.16.840.1.113883.10.20.22.4.49");
			}
			else if(listEncountersFiltered.Count==0) {//If there are no entries in the filtered list, then we want to add a dummy entry since at least one is required.
				Encounter enc=new Encounter();
				listEncountersFiltered.Add(enc);
			}
			for(int i=0;i<listEncountersFiltered.Count;i++) {
				Start("entry","typeCode","DRIV");
				Start("encounter","classCode","ENC","moodCode","EVN");
				TemplateId("2.16.840.1.113883.10.20.22.4.49");
				_w.WriteComment("Encounter Activity Template");//(Page 358)
				Guid();
				StartAndEnd("code","nullFlavor","UNK");//The chart does not say what kind of visit it was. What it was for stands in the diagnosis, below.
				if(listEncountersFiltered[i].DateEncounter.Year<1880) {
					StartAndEnd("effectiveTime","nullFlavor","UNK");
				}
				else {
					StartAndEnd("effectiveTime","value",listEncountersFiltered[i].DateEncounter.ToString("yyyyMMdd"));
				}
				Provider prov=Providers.GetProv(listEncountersFiltered[i].ProvNum);
				if(prov!=null && !prov.IsNotPerson) {
					Start("performer");
					Start("assignedEntity");
					Guid();
					_w.WriteComment("Performer Information");
					if(listEncountersFiltered[i].ProvNum==0) {
						StartAndEnd("code","nullFlavor","UNK");
					}
					else {
						prov=Providers.GetProv(listEncountersFiltered[i].ProvNum);
						StartAndEnd("code","code",GetTaxonomy(prov),"codeSystem",strCodeSystemNucc,"codeSystemName",strCodeSystemNameNucc);
					}
					//The assignedPerson element might not be allowed here. If that is the case, then performer is useless, because it would only contain the specialty code. Our HTML output shows the prov name.
					Start("assignedPerson");
					if(listEncountersFiltered[i].ProvNum==0) {
						StartAndEnd("name","nullFlavor","UNK");
					}
					else {
						Start("name");
						if(prov.IsNotPerson) {
							_w.WriteElementString("given","");//Not needed for CCD
						}
						else {
							_w.WriteElementString("given",prov.FName.Trim());
						}
						_w.WriteElementString("family",prov.LName.Trim());
						End("name");
					}
					End("assignedPerson");
					End("assignedEntity");
					End("performer");
				}
				//Possibly add an Instructions Template
				bool isInversion=false;//Specifies that the problem was or was not observed. All problems are "observed" for now.
				Start("entryRelationship","typeCode","SUBJ","inversionInd",isInversion?"true":"false");
				Start("act","classCode","ACT","moodCode","EVN");
				_w.WriteComment("Encounter Diagnosis Template");
				TemplateId("2.16.840.1.113883.10.20.22.4.80");//(Page 362)
				Guid();
				Start("code");
				_w.WriteAttributeString("xsi","type",null,"CE");
				Attribs("code","29308-4","codeSystem",strCodeSystemLoinc,"codeSystemName",strCodeSystemNameLoinc,"displayName","Encounter Diagnosis");
				End("code");
				StartAndEnd("statusCode","code","completed");
				Start("effectiveTime");
				if(listEncountersFiltered[i].DateEncounter.Year<1880) {
					StartAndEnd("low","nullFlavor","UNK");
				}
				else {
					DateElement("low",listEncountersFiltered[i].DateEncounter);
				}
				End("effectiveTime");
				Start("entryRelationship","typeCode","SUBJ","inversionInd",isInversion?"true":"false");
				Start("observation","classCode","OBS","moodCode","EVN","negationInd",isInversion?"true":"false");
				_w.WriteComment("Problem Observation Template");
				TemplateId("2.16.840.1.113883.10.20.22.4.4");//(Page 466)
				Guid();
				StartAndEnd("code","code","409586006","codeSystem",strCodeSystemSnomed,"displayName","Complaint");
				StartAndEnd("statusCode","code","completed");
				Start("effectiveTime");
				if(listEncountersFiltered[i].DateEncounter.Year<1880) {
					StartAndEnd("low","nullFlavor","UNK");
				}
				else {
					DateElement("low",listEncountersFiltered[i].DateEncounter);
				}
				//"If the problem is known to be resolved, but the date of resolution is not known, 
				//then the high element SHALL be present, and the nullFlavor attribute SHALL be set to 'UNK'.
				//Therefore, the existence of an high element within a problem does indicate that the problem has been resolved."
				End("effectiveTime");
				if(listEncountersFiltered[i].CodeSystem!="SNOMEDCT" || string.IsNullOrWhiteSpace(listEncountersFiltered[i].CodeValue)) {
					Start("value");
					_w.WriteAttributeString("xsi","type",null,"CD");
					GenerateCcdOtherCode(listEncountersFiltered[i].CodeSystem,listEncountersFiltered[i].CodeValue);
					End("value");
				}
				else {
					Start("value");
					_w.WriteAttributeString("xsi","type",null,"CD");
					AttribsSnomed(listEncountersFiltered[i].CodeValue,isNameFirst:false);
					End("value");
				}
				End("observation");
				End("entryRelationship");
				End("act");
				End("entryRelationship");
				End("encounter");
				End("entry");
			}
			End("section");
			End("component");
		}

		///<summary>Helper for GenerateCCD().</summary>
		private void GenerateCcdSectionFunctionalStatus(bool hasFunctionalStatus) {
			_w.WriteComment(@"
=====================================================================================================
Functional and Cognitive Status
=====================================================================================================");
			List<Disease> listProblemsFiltered;
			if(!hasFunctionalStatus) {
				listProblemsFiltered=new List<Disease>();
			}
			else {
				listProblemsFiltered=_listProblemsFuncFiltered;
			}
			Start("component");
			Start("section");
			TemplateId("2.16.840.1.113883.10.20.22.2.14");//Functional Status section. There is only one allowed template id.
			_w.WriteComment("Functional Status section template");//(Page 232)
			StartAndEnd("code","code","47420-5","codeSystem",strCodeSystemLoinc,"codeSystemName",strCodeSystemNameLoinc,"displayName","Functional Status");
			_w.WriteElementString("title","Functional Status");
			Start("text");//The following text will be parsed as html with a style sheet to be human readable.
			if(listProblemsFiltered.Count>0 && hasFunctionalStatus) {
				Start("table","width","100%","border","1");
				Start("thead");
				Start("tr");
				_w.WriteElementString("th","Condition");
				_w.WriteElementString("th","Effective Dates");
				_w.WriteElementString("th","Condition Status");
				End("tr");
				End("thead");
				Start("tbody");
				for(int i=0;i<listProblemsFiltered.Count;i++) {
					Start("tr");
					string problemName=GetProblemName(listProblemsFiltered[i],out string snomedCode);
					_w.WriteElementString("td",GetProblemText(listProblemsFiltered[i],snomedCode,problemName));
					if(listProblemsFiltered[i].FunctionStatus==FunctionalStatus.FunctionalResult || listProblemsFiltered[i].FunctionStatus==FunctionalStatus.CognitiveResult) {
						DateText("td",listProblemsFiltered[i].DateStart);
					}
					else {//functional problem and cognitive problem
						if(listProblemsFiltered[i].DateStop.Year>1880) {
							_w.WriteElementString("td",listProblemsFiltered[i].DateStart.ToString("yyyyMMdd")+" to "+listProblemsFiltered[i].DateStop.ToString("yyyyMMdd"));
						}
						else {
							DateText("td",listProblemsFiltered[i].DateStart);
						}
					}
					_w.WriteElementString("td","Completed");
					End("tr");
				}
				End("tbody");
				End("table");
			}
			else {
				_w.WriteString(GetTextNone(hasFunctionalStatus));
			}
			End("text");
			if(listProblemsFiltered.Count==0 && hasFunctionalStatus) {//An empty entry. A section that was left out of the document has none, because none is required here.
				Disease dis=new Disease();
				dis.FunctionStatus=FunctionalStatus.FunctionalProblem;//Just needs a version other than problem.
				listProblemsFiltered.Add(dis);
			}
			for(int i=0;i<listProblemsFiltered.Count;i++) {
				string problemName="";
				string snomedCode="";
				if(listProblemsFiltered[i].PatNum!=0) {
					problemName=GetProblemName(listProblemsFiltered[i],out snomedCode);
				}
				Start("entry","typeCode","DRIV");
				Start("observation","classCode","OBS","moodCode","EVN");
				if(listProblemsFiltered[i].FunctionStatus==FunctionalStatus.FunctionalResult) {
					TemplateId("2.16.840.1.113883.10.20.22.4.67");//(Page 383)
					_w.WriteComment("Functional Status Result Observation");
					Guid();
					StartAndEnd("code","code","54744-8","codeSystem",strCodeSystemLoinc,"codeSystemName",strCodeSystemNameLoinc);
					StartAndEnd("statusCode","code","completed");
					if(listProblemsFiltered[i].DateStart.Year<1880) {
						StartAndEnd("effectiveTime","nullFlavor","UNK");
					}
					else {
						DateElement("effectiveTime",listProblemsFiltered[i].DateStart);
					}
					if(snomedCode=="") {
						Start("value");
						_w.WriteAttributeString("xsi","type",null,"CD");
						GenerateCcdOtherCode(problemName,GetProblemCodesIcd(listProblemsFiltered[i]));
						End("value");
					}
					else {
						Start("value");
						_w.WriteAttributeString("xsi","type",null,"CD");
						Attribs("code",snomedCode,"displayName",problemName,"codeSystem",strCodeSystemSnomed,"codeSystemName",strCodeSystemNameSnomed);
						End("value");
					}
				}
				else if(listProblemsFiltered[i].FunctionStatus==FunctionalStatus.CognitiveResult) {
					TemplateId("2.16.840.1.113883.10.20.22.4.74");//(Page 342)
					_w.WriteComment("Cognitive Status Result Observation");
					Guid();
					StartAndEnd("code","code","5249-2","codeSystem",strCodeSystemLoinc,"codeSystemName",strCodeSystemNameLoinc);
					StartAndEnd("statusCode","code","completed");
					if(listProblemsFiltered[i].DateStart.Year<1880) {
						StartAndEnd("effectiveTime","nullFlavor","UNK");
					}
					else {
						DateElement("effectiveTime",listProblemsFiltered[i].DateStart);
					}
					if(snomedCode=="") {
						Start("value");
						_w.WriteAttributeString("xsi","type",null,"CD");
						GenerateCcdOtherCode(problemName,GetProblemCodesIcd(listProblemsFiltered[i]));
						End("value");
					}
					else {
						Start("value");
						_w.WriteAttributeString("xsi","type",null,"CD");
						Attribs("code",snomedCode,"displayName",problemName,"codeSystem",strCodeSystemSnomed,"codeSystemName",strCodeSystemNameSnomed);
						End("value");
					}
				}
				else if(listProblemsFiltered[i].FunctionStatus==FunctionalStatus.FunctionalProblem) {
					TemplateId("2.16.840.1.113883.10.20.22.4.68");//(Page 379)
					_w.WriteComment("Functional Status Problem Observation");
					Guid();
					StartAndEnd("code","code","404684003","codeSystem",strCodeSystemSnomed,"codeSystemName",strCodeSystemNameSnomed,"displayName","Finding of Functional Performance and Activity");
					StartAndEnd("statusCode","code","completed");
					Start("effectiveTime");
					if(listProblemsFiltered[i].DateStart.Year<1880) {
						StartAndEnd("low","nullFlavor","UNK");
					}
					else {
						DateElement("low",listProblemsFiltered[i].DateStart);
					}
					//"If the problem is known to be resolved, but the date of resolution is not known, then the high element SHALL be present, and 
					//the nullFlavor attribute SHALL be set to 'UNK'. Therefore, the existence of an high element within a problem does indicate that the problem has been resolved."
					if(listProblemsFiltered[i].ProbStatus!=ProblemStatus.Active) {//A high, even an unknown one, says that the problem has ended.
						DateElement("high",GetDateStop(listProblemsFiltered[i].DateStart,listProblemsFiltered[i].DateStop));
					}
					End("effectiveTime");
					if(snomedCode=="") {
						Start("value");
						_w.WriteAttributeString("xsi","type",null,"CD");
						GenerateCcdOtherCode(problemName,GetProblemCodesIcd(listProblemsFiltered[i]));
						End("value");
					}
					else {
						Start("value");
						_w.WriteAttributeString("xsi","type",null,"CD");
						Attribs("code",snomedCode,"displayName",problemName,"codeSystem",strCodeSystemSnomed,"codeSystemName",strCodeSystemNameSnomed);
						End("value");
					}
				}
				else if(listProblemsFiltered[i].FunctionStatus==FunctionalStatus.CognitiveProblem) {
					TemplateId("2.16.840.1.113883.10.20.22.4.73");//(Page 336)
					_w.WriteComment("Cognitive Status Problem Observation");
					Guid();
					StartAndEnd("code","code","373930000","codeSystem",strCodeSystemSnomed,"codeSystemName",strCodeSystemNameSnomed,"displayName","Cognitive Function Finding");
					StartAndEnd("statusCode","code","completed");
					//"If the problem is known to be resolved, but the date of resolution is not known, then the high element SHALL be present, and 
					//the nullFlavor attribute SHALL be set to 'UNK'. Therefore, the existence of a high element within a problem does indicate that the problem has been resolved."
					Start("effectiveTime");
					if(listProblemsFiltered[i].DateStart.Year<1880) {
						StartAndEnd("low","nullFlavor","UNK");
					}
					else {
						DateElement("low",listProblemsFiltered[i].DateStart);
					}
					if(listProblemsFiltered[i].ProbStatus!=ProblemStatus.Active) {//A high, even an unknown one, says that the problem has ended.
						DateElement("high",GetDateStop(listProblemsFiltered[i].DateStart,listProblemsFiltered[i].DateStop));
					}
					End("effectiveTime");
					if(snomedCode=="") {
						Start("value");
						_w.WriteAttributeString("xsi","type",null,"CD");
						GenerateCcdOtherCode(problemName,GetProblemCodesIcd(listProblemsFiltered[i]));
						End("value");
					}
					else {
						Start("value");
						_w.WriteAttributeString("xsi","type",null,"CD");
						Attribs("code",snomedCode,"displayName",problemName,"codeSystem",strCodeSystemSnomed,"codeSystemName",strCodeSystemNameSnomed);
						End("value");
					}
				}
				End("observation");
				End("entry");
			}
			End("section");
			End("component");
		}

		///<summary>Helper for GenerateCCD().</summary>
		private void GenerateCcdSectionImmunizations(bool hasImmunization) {
			_w.WriteComment(@"
=====================================================================================================
Immunizations
=====================================================================================================");
			List<VaccinePat> listVaccinePatsFiltered;
			if(!hasImmunization) {
				listVaccinePatsFiltered=new List<VaccinePat>();
			}
			else {
				listVaccinePatsFiltered=_listVaccinePatsFiltered;
			}
			Start("component");
			Start("section");
			TemplateId("2.16.840.1.113883.10.20.22.2.2.1");//Immunizations section with coded entries required.
			_w.WriteComment("Immunizations section template");
			StartAndEnd("code","code","11369-6","codeSystem",strCodeSystemLoinc,"codeSystemName",strCodeSystemNameLoinc,"displayName","History of immunizations");
			_w.WriteElementString("title","Immunizations");
			Start("text");//The following text will be parsed as html with a style sheet to be human readable.
			if(listVaccinePatsFiltered.Count>0 && hasImmunization) {
				Start("table","width","100%","border","1");
				Start("thead");
				Start("tr");
				_w.WriteElementString("th","Vaccine");
				_w.WriteElementString("th","Date");
				_w.WriteElementString("th","Status");
				End("tr");
				End("thead");
				Start("tbody");
				for(int i=0;i<listVaccinePatsFiltered.Count;i++) {
					Start("tr");
					string vaccineName=GetVaccineName(listVaccinePatsFiltered[i],out string cvxCode);
					_w.WriteElementString("td",cvxCode=="" ? vaccineName : cvxCode+" - "+vaccineName);
					if(listVaccinePatsFiltered[i].DateTimeStart.Year<1880) {
						_w.WriteElementString("td","");
					}
					else {
						DateText("td",listVaccinePatsFiltered[i].DateTimeStart);
					}
					_w.WriteElementString("td",GetVaccineStatus(listVaccinePatsFiltered[i].CompletionStatus));
					End("tr");
				}
				End("tbody");
				End("table");
			}
			else {
				_w.WriteString(GetTextNone(hasImmunization));
			}
			End("text");
			if(!hasImmunization) {
				GenerateCcdEntryNotIncluded("substanceAdministration","SBADM","2.16.840.1.113883.10.20.22.4.52");
			}
			else if(listVaccinePatsFiltered.Count==0) {//If there are no entries in the filtered list, then we want to add a dummy entry since at least one is required.
				VaccinePat vacPat=new VaccinePat();
				listVaccinePatsFiltered.Add(vacPat);
			}
			for(int i=0;i<listVaccinePatsFiltered.Count;i++) {
				string vaccineName="";
				string cvxCode="";
				if(listVaccinePatsFiltered[i].VaccinePatNum!=0) {
					vaccineName=GetVaccineName(listVaccinePatsFiltered[i],out cvxCode);
				}
				Start("entry","typeCode","DRIV");
				Start("substanceAdministration","classCode","SBADM","moodCode","EVN","negationInd",listVaccinePatsFiltered[i].CompletionStatus.In(VaccineCompletionStatus.NotAdministered,VaccineCompletionStatus.Refused)?"true":"false");//true: it was not given
				TemplateId("2.16.840.1.113883.10.20.22.4.52");
				_w.WriteComment("Immunization Activity Template");
				Guid();
				StartAndEnd("statusCode","code","completed");
				Start("effectiveTime");
				_w.WriteAttributeString("xsi","type",null,"IVL_TS");
				if(listVaccinePatsFiltered[i].DateTimeStart.Year<1880) {
					Attribs("nullFlavor","UNK");
				}
				else {
					Attribs("value",listVaccinePatsFiltered[i].DateTimeStart.ToString("yyyyMMdd"));
				}
				End("effectiveTime");
				Start("consumable");
				Start("manufacturedProduct","classCode","MANU");
				TemplateId("2.16.840.1.113883.10.20.22.4.54");
				_w.WriteComment("Immunization Medication Information");
				Start("manufacturedMaterial");
				if(cvxCode=="") {
					CodeNoCode(vaccineName);
				}
				else {
					StartAndEnd("code","code",cvxCode,"codeSystem",strCodeSystemCvx,"displayName",vaccineName,"codeSystemName",strCodeSystemNameCvx);
				}
				End("manufacturedMaterial");
				End("manufacturedProduct");
				End("consumable");
				if(listVaccinePatsFiltered[i].CompletionStatus==VaccineCompletionStatus.Refused && listVaccinePatsFiltered[i].RefusalReason!=VaccineRefusalReason.None) {
					GenerateCcdRefusalReason(listVaccinePatsFiltered[i]);
				}
				//Possibly add an Instructions Template
				End("substanceAdministration");
				End("entry");
			}
			End("section");
			End("component");
		}

		///<summary>Why a vaccine was refused, in the codes of the standard (value set No Immunization Reason, 2.16.840.1.113883.1.11.19717).</summary>
		private void GenerateCcdRefusalReason(VaccinePat vaccinePat) {
			const string codeSystemActReason="2.16.840.1.113883.5.8";
			Start("entryRelationship","typeCode","RSON");
			Start("observation","classCode","OBS","moodCode","EVN");
			TemplateId("2.16.840.1.113883.10.20.22.4.53");
			_w.WriteComment("Immunization Refusal Reason");
			Guid();
			if(vaccinePat.RefusalReason==VaccineRefusalReason.ReligiousExemption) {
				StartAndEnd("code","code","RELIG","codeSystem",codeSystemActReason,"codeSystemName","ActReason","displayName","religious objection");
			}
			else if(vaccinePat.RefusalReason==VaccineRefusalReason.Other) {//none of the codes: the note says why
				Start("code","nullFlavor","OTH");
				_w.WriteElementString("originalText",vaccinePat.Note);
				End("code");
			}
			else {//the parent's or the patient's decision
				StartAndEnd("code","code","PATOBJ","codeSystem",codeSystemActReason,"codeSystemName","ActReason","displayName","patient objection");
			}
			StartAndEnd("statusCode","code","completed");
			End("observation");
			End("entryRelationship");
		}

		///<summary>What the table of the document says of a vaccine.</summary>
		private static string GetVaccineStatus(VaccineCompletionStatus vaccineCompletionStatus) {
			switch(vaccineCompletionStatus) {
				case VaccineCompletionStatus.Refused:
					return "Refused";
				case VaccineCompletionStatus.NotAdministered:
					return "Not administered";
				case VaccineCompletionStatus.PartiallyAdministered:
					return "Partially administered";
				default:
					return "Completed";
			}
		}

		///<summary>Helper for GenerateCCD().</summary>
		private void GenerateCcdSectionInstructions(string instructions) {
			if(instructions==null) {
				return;
			}
			_w.WriteComment(@"
=====================================================================================================
Instructions
=====================================================================================================");
			Start("component");
			Start("section");
			TemplateId("2.16.840.1.113883.10.20.22.2.45");//Instructions template
			_w.WriteComment("Instructions section template");
			StartAndEnd("code","code","69730-0","codeSystem",strCodeSystemLoinc,"codeSystemName",strCodeSystemNameLoinc,"displayName","History of immunizations");
			_w.WriteElementString("title","Instructions");
			Start("text");//The following text will be parsed as html with a style sheet to be human readable.\
			if(instructions=="") {
				_w.WriteString("No instructions given");
			}
			else {
				_w.WriteString(instructions);
			}
			End("text");
			End("section");
			End("component");
		}

		///<summary>Helper for GenerateCCD().</summary>
		private void GenerateCcdSectionMedications(bool hasMedication) {
			_w.WriteComment(@"
=====================================================================================================
Medications
=====================================================================================================");
			List<MedicationPat> listMedPatsFiltered=new List<MedicationPat>();
			if(!hasMedication) {
				listMedPatsFiltered=new List<MedicationPat>();
			}
			else {
				listMedPatsFiltered=_listMedPatsFiltered;
			}
			Start("component");
			Start("section");
			TemplateId("2.16.840.1.113883.10.20.22.2.1.1");//Medication section with coded entries required.
			_w.WriteComment("Medications section template");
			StartAndEnd("code","code","10160-0","codeSystem",strCodeSystemLoinc,"codeSystemName",strCodeSystemNameLoinc,"displayName","History of medication use");
			_w.WriteElementString("title","Medications");
			Start("text");//The following text will be parsed as html with a style sheet to be human readable.
			if(listMedPatsFiltered.Count>0 && hasMedication) {
				Start("table","width","100%","border","1");
				Start("thead");
				Start("tr");
				_w.WriteElementString("th","Medication");
				_w.WriteElementString("th","Directions");
				_w.WriteElementString("th","Start Date");
				_w.WriteElementString("th","End Date");
				_w.WriteElementString("th","Status");
				_w.WriteElementString("th","Indications");
				_w.WriteElementString("th","Fill Instructions");
				End("tr");
				End("thead");
				Start("tbody");
				for(int i=0;i<listMedPatsFiltered.Count;i++) {
					string strMedName=GetMedicationName(listMedPatsFiltered[i]);
					Start("tr");
					if(listMedPatsFiltered[i].RxCui==0) {
						_w.WriteElementString("td",strMedName);
					}
					else {
						_w.WriteElementString("td",listMedPatsFiltered[i].RxCui+" - "+strMedName);//Medication
					}
					_w.WriteElementString("td",listMedPatsFiltered[i].PatNote);//Directions
					if(listMedPatsFiltered[i].DateStart.Year<1880) {
						_w.WriteElementString("td","");//Directions
					}
					else {
						DateText("td",listMedPatsFiltered[i].DateStart);//Start Date
					}
					if(listMedPatsFiltered[i].DateStop.Year<1880) {
						_w.WriteElementString("td","");//Directions
					}
					else {
						DateText("td",listMedPatsFiltered[i].DateStop);//End Date
					}
					_w.WriteElementString("td",MedicationPats.IsMedActive(listMedPatsFiltered[i])?"Active":"Inactive");//Status
					_w.WriteElementString("td","");//Indications (The conditions which make the medication necessary). We do not record this information anywhere.
					_w.WriteElementString("td","");//Fill Instructions (Generic substitution allowed or not). We do not record this information anywhere.
					End("tr");
				}
				End("tbody");
				End("table");
			}
			else {
				_w.WriteString(GetTextEmpty(hasMedication));
			}
			End("text");
			if(listMedPatsFiltered.Count==0) {//At least one entry is required: one that says that there is no information.
				string nullFlavor=hasMedication ? "NI" : NOT_INCLUDED;
				Start("entry","typeCode","DRIV");
				Start("substanceAdministration","classCode","SBADM","moodCode","EVN","nullFlavor",nullFlavor);
				TemplateId("2.16.840.1.113883.10.20.22.4.16");//Medication activity template
				StartAndEnd("id","nullFlavor",nullFlavor);
				StartAndEnd("statusCode","code","completed");
				IntervalNoInformation(hasMedication,hasHigh:true);
				Start("consumable");
				Start("manufacturedProduct","classCode","MANU");
				TemplateId("2.16.840.1.113883.10.20.22.4.23");//Medication Information template
				Start("manufacturedMaterial");
				StartAndEnd("code","nullFlavor",nullFlavor);
				End("manufacturedMaterial");
				End("manufacturedProduct");
				End("consumable");
				End("substanceAdministration");
				End("entry");
			}
			for(int i=0;i<listMedPatsFiltered.Count;i++) {
				string strMedName=GetMedicationName(listMedPatsFiltered[i]);
				Start("entry","typeCode","DRIV");
				Start("substanceAdministration","classCode","SBADM","moodCode","EVN");
				TemplateId("2.16.840.1.113883.10.20.22.4.16");
				_w.WriteComment("Medication activity template");
				Guid();
				if(String.IsNullOrEmpty(listMedPatsFiltered[i].PatNote)) {
					StartAndEnd("text","nullFlavor","UNK");
				}
				else {
					_w.WriteElementString("text",listMedPatsFiltered[i].PatNote);
				}
				StartAndEnd("statusCode","code",MedicationPats.IsMedActive(listMedPatsFiltered[i])?"active":"completed");
				Start("effectiveTime");
				_w.WriteAttributeString("xsi","type",null,"IVL_TS");
				if(listMedPatsFiltered[i].DateStart.Year<1880) {
					StartAndEnd("low","nullFlavor","UNK");
				}
				else {
					DateElement("low",listMedPatsFiltered[i].DateStart);//Only one of these dates can be null, because of our filter above.
				}
				DateElement("high",GetDateStop(listMedPatsFiltered[i].DateStart,listMedPatsFiltered[i].DateStop));//Required, also while the patient takes it.
				End("effectiveTime");
				Start("consumable");
				Start("manufacturedProduct","classCode","MANU");
				TemplateId("2.16.840.1.113883.10.20.22.4.23");//Medication Information template.
				Guid();
				Start("manufacturedMaterial");
				//The code must be an RxNorm.
				if(listMedPatsFiltered[i].RxCui==0) {
					Start("code","nullFlavor","UNK");
					_w.WriteElementString("originalText",strMedName);
				}
				else {
					Start("code","code",listMedPatsFiltered[i].RxCui.ToString(),"codeSystem",strCodeSystemRxNorm,"displayName",strMedName,"codeSystemName",strCodeSystemNameRxNorm);
				}
				End("code");
				End("manufacturedMaterial");
				End("manufacturedProduct");
				End("consumable");
				End("substanceAdministration");
				End("entry");
			}
			End("section");
			End("component");
		}

		///<summary>Helper for GenerateCCD().</summary>
		private void GenerateCcdSectionPlanOfCare(bool hasPlanOfCare) {
			_w.WriteComment(@"
=====================================================================================================
Care Plan
=====================================================================================================");
			List<EhrCarePlan> listEhrCarePlansFiltered;
			if(!hasPlanOfCare) {
				listEhrCarePlansFiltered=new List<EhrCarePlan>();
			}
			else {
				listEhrCarePlansFiltered=_listEhrCarePlansFiltered;
			}
			Start("component");
			Start("section");
			TemplateId("2.16.840.1.113883.10.20.22.2.10");//Only one template id allowed (unlike other sections).
			_w.WriteComment("Plan of Care section template");
			StartAndEnd("code","code","18776-5","codeSystem",strCodeSystemLoinc,"codeSystemName",strCodeSystemNameLoinc,"displayName","Treatment plan");
			_w.WriteElementString("title","Care Plan");
			Start("text");//The following text will be parsed as html with a style sheet to be human readable.
			if(listEhrCarePlansFiltered.Count>0 && hasPlanOfCare) {
				Start("table","width","100%","border","1");
				Start("thead");
				Start("tr");
				_w.WriteElementString("th","Planned Activity");
				_w.WriteElementString("th","Planned Date");
				End("tr");
				End("thead");
				Start("tbody");
				for(int i=0;i<listEhrCarePlansFiltered.Count;i++) {
					Start("tr");
					string education=string.IsNullOrWhiteSpace(listEhrCarePlansFiltered[i].SnomedEducation) ? "" : GetCodeName("SNOMEDCT",listEhrCarePlansFiltered[i].SnomedEducation);
					if(education=="" && String.IsNullOrEmpty(listEhrCarePlansFiltered[i].Instructions)) {
						_w.WriteElementString("td","");//Planned Activity
					}
					else {
						_w.WriteElementString("td","Goal: "+education+"; Instructions: "+listEhrCarePlansFiltered[i].Instructions);//Planned Activity
					}
					if(listEhrCarePlansFiltered[i].DatePlanned.Year<1880) {
						_w.WriteElementString("td","");
					}
					else {
						DateText("td",listEhrCarePlansFiltered[i].DatePlanned);//Planned Date
					}
					End("tr");
				}
				End("tbody");
				End("table");
			}
			else {
				_w.WriteString(GetTextNone(hasPlanOfCare));
			}
			End("text");
			if(listEhrCarePlansFiltered.Count==0 && hasPlanOfCare) {//An empty entry. A section that was left out of the document has none, because none is required here.
				EhrCarePlan eCP=new EhrCarePlan();
				listEhrCarePlansFiltered.Add(eCP);
			}
			for(int i=0;i<listEhrCarePlansFiltered.Count;i++) {
				Start("entry","typeCode","DRIV");
				Start("act","classCode","ACT","moodCode","INT");
				TemplateId("2.16.840.1.113883.10.20.22.4.20");
				_w.WriteComment("Instructions template");
				Start("code");
				_w.WriteAttributeString("xsi","type",null,"CE");
				if(string.IsNullOrWhiteSpace(listEhrCarePlansFiltered[i].SnomedEducation)) {
					Attribs("nullFlavor","UNK");
				}
				else {
					Attribs("code",listEhrCarePlansFiltered[i].SnomedEducation,"codeSystem",strCodeSystemSnomed);
					string description=Snomeds.GetByCode(listEhrCarePlansFiltered[i].SnomedEducation)?.Description;
					if(!string.IsNullOrWhiteSpace(description)) {
						Attribs("displayName",description);
					}
				}
				End("code");
				if(listEhrCarePlansFiltered[i].Instructions=="") {
					StartAndEnd("text","nullFlavor","UNK");
				}
				else {
					_w.WriteElementString("text",listEhrCarePlansFiltered[i].Instructions);
				}
				StartAndEnd("statusCode","code","completed");
				End("act");
				End("entry");
			}
			End("section");
			End("component");
		}

		///<summary>Helper for GenerateCCD().  Problem section.</summary>
		private void GenerateCcdSectionProblems(bool hasProblem) {
			_w.WriteComment(@"
=====================================================================================================
Problems
=====================================================================================================");
			List<Disease> listProblemsFiltered;
			if(!hasProblem) {
				listProblemsFiltered=new List<Disease>();
			}
			else {
				listProblemsFiltered=_listProblemsFiltered;
			}
			Start("component");
			Start("section");
			TemplateId("2.16.840.1.113883.10.20.22.2.5.1");//Problems section with coded entries required.
			_w.WriteComment("Problems section template");
			StartAndEnd("code","code","11450-4","codeSystem",strCodeSystemLoinc,"codeSystemName",strCodeSystemNameLoinc,"displayName","Problem list");
			_w.WriteElementString("title","Problems");
			Start("text");//The following text will be parsed as html with a style sheet to be human readable.
			if(listProblemsFiltered.Count>0 && hasProblem) {
				Start("table","width","100%","border","1");
				Start("thead");
				Start("tr");
				_w.WriteElementString("th","Problem");
				_w.WriteElementString("th","Date Start");
				_w.WriteElementString("th","Date End");
				_w.WriteElementString("th","Status");
				End("tr");
				End("thead");
				Start("tbody");
				for(int i=0;i<listProblemsFiltered.Count;i++) {
					string problemName=GetProblemName(listProblemsFiltered[i]);
					string snomedCode=GetProblemCode(listProblemsFiltered[i]);
					Start("tr");
					_w.WriteElementString("td",GetProblemText(listProblemsFiltered[i],snomedCode,problemName));
					if(listProblemsFiltered[i].DateStart.Year<1880) {
						_w.WriteElementString("td","");//Directions
					}
					else {
						DateText("td",listProblemsFiltered[i].DateStart);//Start Date
					}
					if(listProblemsFiltered[i].DateStop.Year<1880) {
						_w.WriteElementString("td","");//Directions
					}
					else {
						DateText("td",listProblemsFiltered[i].DateStop);//End Date
					}
					string status="Resolved";
					if(listProblemsFiltered[i].ProbStatus==ProblemStatus.Active) {
						status="Active";
					}
					else if(listProblemsFiltered[i].ProbStatus==ProblemStatus.Inactive) {
						status="Inactive";
					}
					_w.WriteElementString("td",status);
					End("tr");
				}
				End("tbody");
				End("table");
			}
			else {
				_w.WriteString(GetTextEmpty(hasProblem));
			}
			End("text");
			if(listProblemsFiltered.Count==0) {//At least one entry is required: one that says that there is no information.
				string nullFlavor=hasProblem ? "NI" : NOT_INCLUDED;
				Start("entry","typeCode","DRIV");
				Start("act","classCode","ACT","moodCode","EVN","nullFlavor",nullFlavor);
				TemplateId("2.16.840.1.113883.10.20.22.4.3");//Problem Concern Act template
				StartAndEnd("id","nullFlavor",nullFlavor);
				StartAndEnd("code","code","CONC","codeSystem","2.16.840.1.113883.5.6","displayName","Concern");
				StartAndEnd("statusCode","code","completed");
				IntervalNoInformation(hasProblem,hasHigh:false);
				Start("entryRelationship","typeCode","SUBJ");
				Start("observation","classCode","OBS","moodCode","EVN","nullFlavor",nullFlavor);
				TemplateId("2.16.840.1.113883.10.20.22.4.4");//Problem Observation template
				StartAndEnd("id","nullFlavor",nullFlavor);
				StartAndEnd("code","code","55607006","codeSystem",strCodeSystemSnomed,"displayName","Problem");
				StartAndEnd("statusCode","code","completed");
				IntervalNoInformation(hasProblem,hasHigh:false);
				ValueNoCode("CD",nullFlavor,"");
				End("observation");
				End("entryRelationship");
				End("act");
				End("entry");
			}
			for(int i=0;i<listProblemsFiltered.Count;i++) {//Fill Problems Info
				string problemName=GetProblemName(listProblemsFiltered[i]);
				string snomedCode=GetProblemCode(listProblemsFiltered[i]);
				string status="Resolved";
				string statusCode="413322009";
				string statusOther="completed";
				if(listProblemsFiltered[i].ProbStatus==ProblemStatus.Active) {
					status="Active";
					statusCode="55561003";
					statusOther="active";
				}
				else if(listProblemsFiltered[i].ProbStatus==ProblemStatus.Inactive) {
					status="Inactive";
					statusCode="73425007";
				}
				Start("entry","typeCode","DRIV");
				Start("act","classCode","ACT","moodCode","EVN");
				_w.WriteComment("Problem Concern Act template");//Concern Act Section
				TemplateId("2.16.840.1.113883.10.20.22.4.3");
				Guid();
				StartAndEnd("code","code","CONC","codeSystem","2.16.840.1.113883.5.6","displayName","Concern");
				StartAndEnd("statusCode","code",statusOther);//Allowed values: active, suspended, aborted, completed.
				Start("effectiveTime");
				if(listProblemsFiltered[i].DateStart.Year<1880) {
					StartAndEnd("low","nullFlavor","UNK");
				}
				else {
					DateElement("low",listProblemsFiltered[i].DateStart);
				}
				if(listProblemsFiltered[i].ProbStatus!=ProblemStatus.Active) {//A high, even an unknown one, says that the problem has ended.
					DateElement("high",GetDateStop(listProblemsFiltered[i].DateStart,listProblemsFiltered[i].DateStop));
				}
				End("effectiveTime");
				Start("entryRelationship","typeCode","SUBJ");
				Start("observation","classCode","OBS","moodCode","EVN");
				_w.WriteComment("Problem Observation template");//Observation Section
				TemplateId("2.16.840.1.113883.10.20.22.4.4");
				Guid();
				string snomedProblemType=string.IsNullOrWhiteSpace(listProblemsFiltered[i].SnomedProblemType) ? "55607006" : listProblemsFiltered[i].SnomedProblemType;
				Start("code","code",snomedProblemType,"codeSystem",strCodeSystemSnomed);
				if(GetProblemTypeName(snomedProblemType)!="") {
					Attribs("displayName",GetProblemTypeName(snomedProblemType));
				}
				End("code");
				StartAndEnd("statusCode","code","completed");//Allowed values: completed.
				Start("effectiveTime");
				if(listProblemsFiltered[i].DateStart.Year<1880) {
					StartAndEnd("low","nullFlavor","UNK");
				}
				else {
					DateElement("low",listProblemsFiltered[i].DateStart);
				}
				if(listProblemsFiltered[i].ProbStatus!=ProblemStatus.Active) {//A high, even an unknown one, says that the problem has ended.
					DateElement("high",GetDateStop(listProblemsFiltered[i].DateStart,listProblemsFiltered[i].DateStop));
				}
				End("effectiveTime");
				if(snomedCode=="") {
					Start("value");
					_w.WriteAttributeString("xsi","type",null,"CD");
					GenerateCcdOtherCode(problemName,GetProblemCodesIcd(listProblemsFiltered[i]));
					End("value");
				}
				else {
					Start("value");
					_w.WriteAttributeString("xsi","type",null,"CD");
					Attribs("code",snomedCode,"codeSystem",strCodeSystemSnomed,"displayName",problemName);
					End("value");
				}
				Start("entryRelationship","typeCode","REFR");
				Start("observation","classCode","OBS","moodCode","EVN");
				_w.WriteComment("Status Observation template");//Status Observation Section
				TemplateId("2.16.840.1.113883.10.20.22.4.6");
				Start("code");
				_w.WriteAttributeString("xsi","type",null,"CE");
				Attribs("code","33999-4","codeSystem",strCodeSystemLoinc,"codeSystemName",strCodeSystemNameLoinc,"displayName","Status");
				End("code");
				StartAndEnd("statusCode","code","completed");//Allowed values: completed.
				Start("value");
				_w.WriteAttributeString("xsi","type",null,"CD");
				Attribs("code",statusCode,"codeSystem",strCodeSystemSnomed,"displayName",status);
				End("value");
				End("observation");
				End("entryRelationship");
				End("observation");
				End("entryRelationship");
				End("act");
				End("entry");
			}
			End("section");
			End("component");
		}

		///<summary>Helper for GenerateCCD().</summary>
		private void GenerateCcdSectionProcedures(bool hasProcedure) {
			_w.WriteComment(@"
=====================================================================================================
Procedures
=====================================================================================================");
			List<Procedure> listProcsFiltered;
			if(!hasProcedure) {
				listProcsFiltered=new List<Procedure>();
			}
			else {
				listProcsFiltered=_listProcsFiltered;
			}
			Start("component");
			Start("section");
			TemplateId("2.16.840.1.113883.10.20.22.2.7.1");//Procedures section with coded entries required (Page 285).
			_w.WriteComment("Procedures section template");
			StartAndEnd("code","code","47519-4","codeSystem",strCodeSystemLoinc,"codeSystemName",strCodeSystemNameLoinc,"displayName","History of procedures");
			_w.WriteElementString("title","Procedures");
			Start("text");//The following text will be parsed as html with a style sheet to be human readable.
			if(listProcsFiltered.Count>0 && hasProcedure) {
				bool hasBodySite=false;
				for(int i=0;i<listProcsFiltered.Count;i++) {
					Snomed snomedBodySite=Snomeds.GetByCode(listProcsFiltered[i].SnomedBodySite);//snomedBodySite can be null if procCode.SnomedBodySite is blank or invalid.
					if(snomedBodySite!=null) {
						hasBodySite=true;
						break;
					}
				}
				Start("table","width","100%","border","1");
				Start("thead");
				Start("tr");
				_w.WriteElementString("th","Procedure");
				if(hasBodySite) {
					_w.WriteElementString("th","Body Site");
				}
				_w.WriteElementString("th","Date");
				End("tr");
				End("thead");
				Start("tbody");
				for(int i=0;i<listProcsFiltered.Count;i++) {
					string procName=GetProcedureName(listProcsFiltered[i],out string procCode,out string _,out string _);
					Start("tr");
					_w.WriteElementString("td",procCode=="" ? procName : procCode+" - "+procName);
					if(hasBodySite) {
						Snomed snomedBodySite=Snomeds.GetByCode(listProcsFiltered[i].SnomedBodySite);//snomedBodySite can be null if procCode.SnomedBodySite is blank or invalid.
						if(snomedBodySite==null) {
							_w.WriteElementString("td","");
						}
						else {
							_w.WriteElementString("td",snomedBodySite.SnomedCode+" - "+snomedBodySite.Description);
						}
					}
					if(listProcsFiltered[i].ProcDate.Year<1880) {
						_w.WriteElementString("td","");
					}
					else {
						DateText("td",listProcsFiltered[i].ProcDate);
					}
					End("tr");
				}
				End("tbody");
				End("table");
			}
			else {
				_w.WriteString(GetTextNone(hasProcedure));
			}
			End("text");
			if(!hasProcedure) {
				GenerateCcdEntryNotIncluded("procedure","PROC","2.16.840.1.113883.10.20.22.4.14");
			}
			else if(listProcsFiltered.Count==0) {//If there are no entries in the filtered list, then we want to add a dummy entry since at least one is required.
				Procedure proc=new Procedure();
				listProcsFiltered.Add(proc);
			}
			for(int i=0;i<listProcsFiltered.Count;i++) {
				Start("entry","typeCode","DRIV");
				Start("procedure","classCode","PROC","moodCode","EVN");
				TemplateId("2.16.840.1.113883.10.20.22.4.14");//Procedure Activity Section (Page 487).
				_w.WriteComment("Procedure Activity Template");
				Guid();
				//"This code in a procedure activity SHOULD be selected from LOINC (codeSystem 2.16.840.1.113883.6.1) or SNOMED CT (CodeSystem: 2.16.840.1.113883.6.96),
				//and MAY be selected from CPT-4 (CodeSystem: 2.16.840.1.113883.6.12), ICD9 Procedures (CodeSystem: 2.16.840.1.113883.6.104),
				//ICD10 Procedure Coding System (CodeSystem: 2.16.840.1.113883.6.4) (CONF:7657)."
				//In November of 2013, ONC addopted CDT into EHR certification. http://ehrintelligence.com/2013/11/05/ehr-adoption-may-be-easier-for-dentists-with-new-onc-ruling/
				//The CDT OID is 2.16.840.1.113883.6.13 and the code system description is cdt-ADAcodes.
				string procName="";
				string procCode="";
				string codeSystem="";
				string codeSystemName="";
				if(listProcsFiltered[i].ProcNum!=0) {//0 is the empty one from above.
					procName=GetProcedureName(listProcsFiltered[i],out procCode,out codeSystem,out codeSystemName);
				}
				if(codeSystem=="") {//Not a code that others know, such as one of the practice's own.
					Start("code");
					GenerateCcdOtherCode(procCode=="" ? procName : procCode+" - "+procName,procCode=="" ? null : new[] { ("",CODES_OF_THE_PRACTICE,procCode,procName) });
					End("code");
				}
				else {
					StartAndEnd("code","code",procCode,"codeSystem",codeSystem,"displayName",procName,"codeSystemName",codeSystemName);
				}
				StartAndEnd("statusCode","code","completed");//Allowed values: completed, active, aborted, cancelled.
				if(listProcsFiltered[i].ProcDate.Year<1880) {
					StartAndEnd("effectiveTime","nullFlavor","UNK");
				}
				else {
					DateElement("effectiveTime",listProcsFiltered[i].ProcDate);
				}
				End("procedure");
				End("entry");
			}
			End("section");
			End("component");
		}

		///<summary>Helper for GenerateCCD().</summary>
		private void GenerateCcdSectionReasonForReferral(bool hasReferral,string referralReason) {
			_w.WriteComment(@"
=====================================================================================================
Reason for Referral
=====================================================================================================");
			Start("component");
			Start("section");
			TemplateId("1.3.6.1.4.1.19376.1.5.3.1.3.1");
			_w.WriteComment("Reason for Referral Section Template");
			StartAndEnd("code","codeSystem",strCodeSystemLoinc,"codeSystemName",strCodeSystemNameLoinc,"code","42349-1","displayName","Reason for Referral");
			_w.WriteElementString("title","Reason for Referral");
			Start("text");
			if(!hasReferral) {
				_w.WriteElementString("paragraph","None");
			}
			else {
				_w.WriteElementString("paragraph",referralReason);
			}
			End("text");
			End("section");
			End("component");
		}

		///<summary>Helper for GenerateCCD().  Exports Labs.</summary>
		private void GenerateCcdSectionResults(bool hasSectionResult) {
			_w.WriteComment(@"
=====================================================================================================
Laboratory Test Results
=====================================================================================================");
			List<EhrLabResult> listLabResultFiltered;
			if(!hasSectionResult) {
				listLabResultFiltered=new List<EhrLabResult>();
			}
			else {
				listLabResultFiltered=_listLabResultFiltered;
			}
			EhrLab labPanel;
			Start("component");
			Start("section");
			TemplateId("2.16.840.1.113883.10.20.22.2.3.1");//page 309 Results section with coded entries required.
			_w.WriteComment("Diagnostic Results section template");
			StartAndEnd("code","code","30954-2","codeSystem",strCodeSystemLoinc,"codeSystemName",strCodeSystemNameLoinc,"displayName","Results");
			_w.WriteElementString("title","Diagnostic Results");
			Start("text");//The following text will be parsed as html with a style sheet to be human readable.
			if(listLabResultFiltered.Count>0 && hasSectionResult) {
				Start("table","width","100%","border","1");
				Start("thead");
				Start("tr");
				_w.WriteElementString("th","LOINC Code");
				_w.WriteElementString("th","Test");
				_w.WriteElementString("th","Result");
				_w.WriteElementString("th","Abnormal Flag");
				_w.WriteElementString("th","Date Performed");
				End("tr");
				End("thead");
				Start("tbody");
				for(int i=0;i<listLabResultFiltered.Count;i++) {
					string labName=GetLabName(listLabResultFiltered[i]);
					string value=GetLabValue(listLabResultFiltered[i],out string unit);
					Start("tr");
					_w.WriteElementString("td",IsLoinc(listLabResultFiltered[i]) ? listLabResultFiltered[i].ObservationIdentifierID : (listLabResultFiltered[i].ObservationIdentifierCodeSystemName+" "+listLabResultFiltered[i].ObservationIdentifierID).Trim());//LOINC Code
					string nameShort=IsLoinc(listLabResultFiltered[i]) ? Loincs.GetByCode(listLabResultFiltered[i].ObservationIdentifierID)?.NameShort : "";
					_w.WriteElementString("td",string.IsNullOrWhiteSpace(nameShort) ? labName : nameShort);//Test
					_w.WriteElementString("td",(value+" "+unit).Trim());//Result
					_w.WriteElementString("td",string.Join(", ",GetAbnormalFlags(listLabResultFiltered[i])));//Abnormal Flag
					_w.WriteElementString("td",listLabResultFiltered[i].ObservationDateTime);
					End("tr");
				}
				End("tbody");
				End("table");
			}
			else {
				_w.WriteString(GetTextNone(hasSectionResult));
			}
			End("text");
			if(!hasSectionResult) {
				GenerateCcdEntryNotIncluded("organizer","BATTERY","2.16.840.1.113883.10.20.22.4.1","2.16.840.1.113883.10.20.22.4.2");
			}
			else if(listLabResultFiltered.Count==0) {//If there are no entries in the filtered list, then we want to add a dummy entry since at least one is required.
				EhrLabResult labR=new EhrLabResult();
				listLabResultFiltered.Add(labR);
			}
			List<EhrLab> listEhrLabs=listLabResultFiltered.Exists(x => x.EhrLabNum!=0) ? EhrLabs.GetAllForPat(_patOutCcd.PatNum) : new List<EhrLab>();//the results are the patient's
			for(int i=0;i<listLabResultFiltered.Count;i++) {
				if(listLabResultFiltered[i].EhrLabNum==0) {
					labPanel=new EhrLab();
				}
				else {
					labPanel=listEhrLabs.Find(x => x.EhrLabNum==listLabResultFiltered[i].EhrLabNum)??new EhrLab();
				}
				Loinc labLoinc=Loincs.GetByCode(listLabResultFiltered[i].ObservationIdentifierID);
				Start("entry","typeCode","DRIV");
				Start("organizer","classCode","BATTERY","moodCode","EVN");
				StartAndEnd("templateId","root","2.16.840.1.113883.10.20.22.4.1");
				_w.WriteComment("Result organizer template");
				Guid();
				if(String.IsNullOrEmpty(labPanel.UsiID)) {
					StartAndEnd("code","nullFlavor","NA");//Null allowed for this code.
				}
				else {
					StartAndEnd("code","code",labPanel.UsiID,"codeSystem",strCodeSystemLoinc,"displayName",labPanel.UsiText);//Code systems allowed: LOINC, or other "local codes".
				}
				StartAndEnd("statusCode","code","completed");//page 532 Allowed values: aborted, active, cancelled, completed, held, suspended.
				Start("component");
				Start("observation","classCode","OBS","moodCode","EVN");
				TemplateId("2.16.840.1.113883.10.20.22.4.2");
				_w.WriteComment("Result observation template");
				Guid();
				if(listLabResultFiltered[i].EhrLabResultNum==0) {//The empty one from above.
					StartAndEnd("code","nullFlavor","UNK");
				}
				else if(string.IsNullOrWhiteSpace(listLabResultFiltered[i].ObservationIdentifierID)) {
					CodeNoCode(GetLabName(listLabResultFiltered[i]));
				}
				else if(!IsLoinc(listLabResultFiltered[i])) {
					string codeSystemName=listLabResultFiltered[i].ObservationIdentifierCodeSystemName??"";
					Start("code");
					GenerateCcdOtherCode(GetLabName(listLabResultFiltered[i])=="" ? (codeSystemName+" "+listLabResultFiltered[i].ObservationIdentifierID).Trim() : GetLabName(listLabResultFiltered[i]),
						(codeSystemName=="SCT" ? strCodeSystemSnomed : "",codeSystemName,listLabResultFiltered[i].ObservationIdentifierID,listLabResultFiltered[i].ObservationIdentifierText));
					End("code");
				}
				else {
					Start("code");
					AttribsCode(listLabResultFiltered[i].ObservationIdentifierID,strCodeSystemLoinc,strCodeSystemNameLoinc,string.IsNullOrWhiteSpace(labLoinc?.NameLongCommon) ? GetLabName(listLabResultFiltered[i]) : labLoinc.NameLongCommon);
					End("code");
				}
				StartAndEnd("statusCode","code","completed");//Allowed values: aborted, active, cancelled, completed, held, or suspended.
				DateTime dateTimeEffective=DateTimeFromString(listLabResultFiltered[i].ObservationDateTime);
				if(dateTimeEffective.Year<1880) {
					StartAndEnd("effectiveTime","nullFlavor","UNK");
				}
				else {
					StartAndEnd("effectiveTime","value",listLabResultFiltered[i].ObservationDateTime);
				}
				GenerateCcdLabValue(listLabResultFiltered[i]);
				List<string> listFlags=GetAbnormalFlags(listLabResultFiltered[i]);
				for(int j=0;j<listFlags.Count;j++) {//None at all: nobody said whether it is normal.
					if(_arrayInterpretations.Contains(listFlags[j])) {
						StartAndEnd("interpretationCode","code",listFlags[j],"codeSystem","2.16.840.1.113883.5.83");
					}
					else {
						Start("interpretationCode","nullFlavor","UNK");
						_w.WriteElementString("originalText",listFlags[j]);
						End("interpretationCode");
					}
				}
				Start("referenceRange");
				Start("observationRange");
				if(String.IsNullOrEmpty(listLabResultFiltered[i].referenceRange)) {
					StartAndEnd("text","nullFlavor","UNK");
				}
				else {
					_w.WriteElementString("text",listLabResultFiltered[i].referenceRange);
				}
				End("observationRange");
				End("referenceRange");
				End("observation");
				End("component");
				End("organizer");
				End("entry");
			}
			End("section");
			End("component");
		}

		///<summary>The codes of an abnormal flag (HL7 table 0078) that the value set of the standard has (Observation Interpretation, 2.16.840.1.113883.5.83).</summary>
		private static readonly string[] _arrayInterpretations={ "A",">","H","HH","<","L","LL","B","I","MS","N","R","D","U","S","AA","VS","W" };

		///<summary>The flags as the laboratory writes them.  Empty when it sent none.</summary>
		private static List<string> GetAbnormalFlags(EhrLabResult ehrLabResult) {
			return (ehrLabResult.AbnormalFlags??"").Split(',').Select(x => x.Trim())
				.Where(x => x!="" && x!=nameof(EhrLaboratories.HL70078._null))//no range is defined
				.Select(x => x==nameof(EhrLaboratories.HL70078._gt) ? ">" : x==nameof(EhrLaboratories.HL70078._lt) ? "<" : x).ToList();
		}

		///<summary>The code of what was tested is one of LOINC: the laboratory says so, or it names no code system and the practice's list of LOINC codes has it.</summary>
		private static bool IsLoinc(EhrLabResult ehrLabResult) {
			if(string.IsNullOrWhiteSpace(ehrLabResult.ObservationIdentifierCodeSystemName)) {
				return !string.IsNullOrWhiteSpace(ehrLabResult.ObservationIdentifierID) && Loincs.GetByCode(ehrLabResult.ObservationIdentifierID)!=null;
			}
			return ehrLabResult.ObservationIdentifierCodeSystemName=="LN";
		}

		///<summary>What was tested, in the words of the laboratory.  "" when it sent neither a code nor a name.</summary>
		private static string GetLabName(EhrLabResult ehrLabResult) {
			return new[] { ehrLabResult.ObservationIdentifierText,ehrLabResult.ObservationIdentifierTextAlt,ehrLabResult.ObservationIdentifierTextOriginal,ehrLabResult.ObservationIdentifierIDAlt }
				.FirstOrDefault(x => !string.IsNullOrWhiteSpace(x))??"";
		}

		///<summary>The result as text, whatever its type.  "" when there is none.  unit is "" without one.</summary>
		private static string GetLabValue(EhrLabResult ehrLabResult,out string unit) {
			unit=new[] { ehrLabResult.UnitsID,ehrLabResult.UnitsText,ehrLabResult.UnitsTextOriginal }.FirstOrDefault(x => !string.IsNullOrWhiteSpace(x))??"";
			string text=ehrLabResult.ObservationValueText??"";
			string coded=GetLabValueCoded(ehrLabResult);
			string dateTime=ehrLabResult.ObservationValueDateTime??"";
			string value="";
			switch(ehrLabResult.ValueType) {
				case EhrLaboratories.HL70125.CE:
				case EhrLaboratories.HL70125.CWE:
					value=coded;
					break;
				case EhrLaboratories.HL70125.DT:
				case EhrLaboratories.HL70125.TS:
					value=dateTime;
					break;
				case EhrLaboratories.HL70125.FT:
				case EhrLaboratories.HL70125.ST:
				case EhrLaboratories.HL70125.TX:
					value=text;
					break;
				case EhrLaboratories.HL70125.NM:
					return GetPlainNumber(ehrLabResult.ObservationValueNumeric);
				case EhrLaboratories.HL70125.SN:
					value=ehrLabResult.ObservationValueComparator+GetPlainNumber(ehrLabResult.ObservationValueNumber1);
					if(!string.IsNullOrWhiteSpace(ehrLabResult.ObservationValueSeparatorOrSuffix)) {
						value+=ehrLabResult.ObservationValueSeparatorOrSuffix;
						if(ehrLabResult.ObservationValueSeparatorOrSuffix!="+" || ehrLabResult.ObservationValueNumber2!=0) {//2+
							value+=GetPlainNumber(ehrLabResult.ObservationValueNumber2);
						}
					}
					break;
				case EhrLaboratories.HL70125.TM:
					value=ehrLabResult.ObservationValueTime.ToString(@"hh\:mm\:ss",CultureInfo.InvariantCulture);
					break;
			}
			if(!string.IsNullOrWhiteSpace(value)) {
				return value;
			}
			//The type says nothing about where the value is (a laboratory's own type is read as CE).
			value=new[] { coded,text,dateTime }.FirstOrDefault(x => !string.IsNullOrWhiteSpace(x))??"";
			if(value=="" && ehrLabResult.ObservationValueNumeric!=0) {
				value=GetPlainNumber(ehrLabResult.ObservationValueNumeric);
			}
			return value;
		}

		///<summary>As a person reads and another program takes it, with a period: 0.00001 and not 1E-05.  What is too small or too large to be written out keeps its exponent.</summary>
		public static string GetPlainNumber(double number) {
			string text=number.ToStringNetFx(CultureInfo.InvariantCulture);
			if(!text.Contains('E') || !decimal.TryParse(text,NumberStyles.Float,CultureInfo.InvariantCulture,out decimal plain) || plain==0) {
				return text;
			}
			string textPlain=plain.ToString("0."+new string('#',28),CultureInfo.InvariantCulture);
			return double.Parse(textPlain,CultureInfo.InvariantCulture)==double.Parse(text,CultureInfo.InvariantCulture) ? textPlain : text;
		}

		private static string GetLabValueCoded(EhrLabResult ehrLabResult) {
			string name=new[] { ehrLabResult.ObservationValueCodedElementText,ehrLabResult.ObservationValueCodedElementTextAlt,ehrLabResult.ObservationValueCodedElementTextOriginal }
				.FirstOrDefault(x => !string.IsNullOrWhiteSpace(x))??"";
			string code=new[] { ehrLabResult.ObservationValueCodedElementID,ehrLabResult.ObservationValueCodedElementIDAlt }.FirstOrDefault(x => !string.IsNullOrWhiteSpace(x))??"";
			return code=="" || name=="" ? code+name : code+" - "+name;
		}

		///<summary>Helper for GenerateCcdSectionResults().  A quantity only when it is a number with a unit that stands in the practice's list of units (UCUM), letter for letter.  A coded result by its
		///code.  Everything else as text.</summary>
		private void GenerateCcdLabValue(EhrLabResult ehrLabResult) {
			string value=GetLabValue(ehrLabResult,out string unit);
			if(value=="") {
				Start("value");
				_w.WriteAttributeString("xsi","type",null,"PQ");
				Attribs("nullFlavor","UNK");
				End("value");
				return;
			}
			if(ehrLabResult.ValueType==EhrLaboratories.HL70125.NM && !double.IsNaN(ehrLabResult.ObservationValueNumeric) && !double.IsInfinity(ehrLabResult.ObservationValueNumeric)
				&& unit!="" && (_hashSetUcumCodes??=Ucums.GetAllCodes().ToHashSet()).Contains(unit))
			{
				Start("value");
				_w.WriteAttributeString("xsi","type",null,"PQ");
				Attribs("value",value,"unit",unit);
				End("value");
				return;
			}
			if(ehrLabResult.ValueType==EhrLaboratories.HL70125.CE || ehrLabResult.ValueType==EhrLaboratories.HL70125.CWE) {
				string code=ehrLabResult.ObservationValueCodedElementID;
				string codeSystem=ehrLabResult.ObservationValueCodedElementCodeSystemName??"";
				string name=ehrLabResult.ObservationValueCodedElementText;
				if(string.IsNullOrWhiteSpace(code)) {
					code=ehrLabResult.ObservationValueCodedElementIDAlt;
					codeSystem=ehrLabResult.ObservationValueCodedElementCodeSystemNameAlt??"";
					name=ehrLabResult.ObservationValueCodedElementTextAlt;
				}
				if(!string.IsNullOrWhiteSpace(code)) {
					Start("value");
					_w.WriteAttributeString("xsi","type",null,"CD");
					if(codeSystem=="SCT" || codeSystem=="LN") {
						AttribsCode(code,codeSystem=="SCT" ? strCodeSystemSnomed : strCodeSystemLoinc,codeSystem=="SCT" ? strCodeSystemNameSnomed : strCodeSystemNameLoinc,name);
					}
					else {
						GenerateCcdOtherCode(string.IsNullOrWhiteSpace(name) ? value : name,("",codeSystem,code,name));
					}
					End("value");
					return;
				}
			}
			Start("value");
			_w.WriteAttributeString("xsi","type",null,"ST");
			_w.WriteString((value+" "+unit).Trim());
			End("value");
		}

		///<summary>Helper for GenerateCCD().  Exports smoking and pregnancy information.</summary>
		private void GenerateCcdSectionSocialHistory(bool hasSocialHistory) {
			_w.WriteComment(@"
=====================================================================================================
Social History
=====================================================================================================");
			List<EhrMeasureEvent> listEhrMeasureEventsFiltered;
			if(!hasSocialHistory) {
				listEhrMeasureEventsFiltered=new List<EhrMeasureEvent>();
			}
			else {
				listEhrMeasureEventsFiltered=_listEhrMeasureEventsFiltered;
			}
			listEhrMeasureEventsFiltered.Sort(CompareEhrMeasureEvents);
			//The pattern for this section is special. We do not have any lists to use in this section.
			//The section will always be present with at least one entry, beacuse we know the patient smoking status (which includes the UnknownIfEver option).
			Start("component");
			Start("section");
			TemplateId("2.16.840.1.113883.10.20.22.2.17");//Social History section (page 311). Only one template. No entries are required.
			_w.WriteComment("Social History section template");
			StartAndEnd("code","code","29762-2","codeSystem",strCodeSystemLoinc,"codeSystemName",strCodeSystemNameLoinc,"displayName","Social History");
			_w.WriteElementString("title","Social History");
			Start("text");//The following text will be parsed as html with a style sheet to be human readable.
			if(listEhrMeasureEventsFiltered.Count>0 && hasSocialHistory) {
				Start("table","width","100%","border","1");
				Start("thead");
				Start("tr");
				_w.WriteElementString("th","Social History Element");
				_w.WriteElementString("th","Description");
				_w.WriteElementString("th","Effective Dates");
				End("tr");
				End("thead");
				Start("tbody");
				for(int i=0;i<listEhrMeasureEventsFiltered.Count;i++) {
					Start("tr");
					_w.WriteElementString("td","Smoking");
					_w.WriteElementString("td",GetCodeName(listEhrMeasureEventsFiltered[i].CodeSystemResult,listEhrMeasureEventsFiltered[i].CodeValueResult));
					DateTime dateTimeLow=listEhrMeasureEventsFiltered[i].DateTEvent;
					DateTime dateTimeHigh=DateTime.MinValue;//The last one goes on.
					if(i<listEhrMeasureEventsFiltered.Count-1) {//There is another smoking event after this one (remember, they are sorted by date).
						DateTime dateTimeNext=listEhrMeasureEventsFiltered[i+1].DateTEvent;
						dateTimeHigh=dateTimeNext.Year<1880 ? DateTime.MinValue : dateTimeNext.AddDays(-1);//The day before the next smoking event. Unknown when that has no date.
						if(dateTimeHigh<dateTimeLow) {
							dateTimeHigh=dateTimeLow;//Just in case the user entered two measures for the same date.
						}
					}
					if(dateTimeLow.Year<1880) {
						if(dateTimeHigh.Year<1880) {
							_w.WriteElementString("td","");
						}
						else {
							_w.WriteElementString("td","to "+dateTimeHigh.ToString("yyyyMMdd"));
						}
					}
					else if(dateTimeHigh.Year<1880) {
						if(dateTimeLow.Year<1880) {
							_w.WriteElementString("td","");
						}
						else {
							_w.WriteElementString("td",dateTimeLow.ToString("yyyyMMdd"));
						}
					}
					else {
						_w.WriteElementString("td",dateTimeLow.ToString("yyyyMMdd")+" to "+dateTimeHigh.ToString("yyyyMMdd"));
					}
					End("tr");
				}
				End("tbody");
				End("table");
			}
			else {
				_w.WriteString(GetTextNone(hasSocialHistory));
			}
			End("text");
			if(listEhrMeasureEventsFiltered.Count==0 && hasSocialHistory) {//An empty entry. A section that was left out of the document has none, because none is required here.
				EhrMeasureEvent eME=new EhrMeasureEvent();
				listEhrMeasureEventsFiltered.Add(eME);
			}
			for(int i=0;i<listEhrMeasureEventsFiltered.Count;i++) {
				//Pregnancy Observation Template could easily be added in the future, but for now it is skipped (Page 453)
				Start("entry","typeCode","DRIV");
				Start("observation","classCode","OBS","moodCode","EVN");
				TemplateId("2.16.840.1.113883.10.20.22.4.78");//Smoking Status Observation Section (Page 519).
				_w.WriteComment("Smoking Status Observation Template");
				StartAndEnd("code","code","ASSERTION","codeSystem","2.16.840.1.113883.5.4");
				StartAndEnd("statusCode","code","completed");//Allowed values: completed.
				//The effectiveTime/low element must be present. If the patient is an ex-smoker (8517006), the effectiveTime/high element must also be present. A high says that this status has ended.
				DateTime dateTimeLow=listEhrMeasureEventsFiltered[i].DateTEvent;
				DateTime dateTimeHigh=DateTime.MinValue;
				bool hasEnded=(i<listEhrMeasureEventsFiltered.Count-1);
				if(hasEnded) {//There is another smoking event after this one (remember, they are sorted by date).
					DateTime dateTimeNext=listEhrMeasureEventsFiltered[i+1].DateTEvent;
					dateTimeHigh=dateTimeNext.Year<1880 ? DateTime.MinValue : dateTimeNext.AddDays(-1);//The day before the next smoking event. Unknown when that has no date.
					if(dateTimeHigh<dateTimeLow) {
						dateTimeHigh=dateTimeLow;//Just in case the user entered two measures for the same date.
					}
				}
				Start("effectiveTime");
				if(dateTimeLow.Year<1880) {
					StartAndEnd("low","nullFlavor","UNK");
				}
				else {
					DateElement("low",dateTimeLow);
				}
				if(hasEnded || listEhrMeasureEventsFiltered[i].CodeValueResult=="8517006") {//Unknown for an ex-smoker: the chart does not say when the patient stopped.
					DateElement("high",dateTimeHigh);
				}
				End("effectiveTime");
				if(listEhrMeasureEventsFiltered[i].EhrMeasureEventNum!=0 && listEhrMeasureEventsFiltered[i].CodeSystemResult=="SNOMEDCT") {
					Start("value");
					_w.WriteAttributeString("xsi","type",null,"CD");
					AttribsSnomed(listEhrMeasureEventsFiltered[i].CodeValueResult,isNameFirst:true);
					End("value");
				}
				else {
					Start("value");
					_w.WriteAttributeString("xsi","type",null,"CD");
					GenerateCcdOtherCode(listEhrMeasureEventsFiltered[i].CodeSystemResult,listEhrMeasureEventsFiltered[i].CodeValueResult);
					End("value");
				}
				End("observation");
				End("entry");
			}
			End("section");
			End("component");
		}

		///<summary>Helper for GenerateCcdSectionSocialHistory().  Sort function.  Currently sorts by date ascending.</summary>
		private int CompareEhrMeasureEvents(EhrMeasureEvent ehrMeasureEventL,EhrMeasureEvent ehrMeasureEventR) {
			if(ehrMeasureEventL.DateTEvent<ehrMeasureEventR.DateTEvent) {
				return -1;
			}
			else if(ehrMeasureEventL.DateTEvent>ehrMeasureEventR.DateTEvent) {
				return 1;
			}
			if(ehrMeasureEventL.DateTEvent.Year<1880) {//Without a date, in the order they were written down.
				return ehrMeasureEventL.EhrMeasureEventNum.CompareTo(ehrMeasureEventR.EhrMeasureEventNum);
			}
			return 0;//equal
		}

		///<summary>Helper for GenerateCCD().</summary>
		private void GenerateCcdSectionVitalSigns(bool hasVitalSign) {//Currently just a skeleton
			_w.WriteComment(@"
=====================================================================================================
Vital Signs
=====================================================================================================");
			List<Vitalsign> listVitalSignsFiltered;
			if(!hasVitalSign) {
				listVitalSignsFiltered=new List<Vitalsign>();
			}
			else {
				listVitalSignsFiltered=_listVitalSignsFiltered;
			}
			Start("component");
			Start("section");
			TemplateId("2.16.840.1.113883.10.20.22.2.4.1");//Vital signs section with coded entries required.
			_w.WriteComment("Vital Signs section template");
			StartAndEnd("code","code","8716-3","codeSystem",strCodeSystemLoinc,"codeSystemName",strCodeSystemNameLoinc,"displayName","Vital Signs");
			_w.WriteElementString("title","Vital Signs");
			Start("text");//The following text will be parsed as html with a style sheet to be human readable.
			if(listVitalSignsFiltered.Count>0 && hasVitalSign) {
				Start("table","width","100%","border","1");
				Start("thead");
				Start("tr");
				_w.WriteElementString("th","Date");
				_w.WriteElementString("th","Height");
				_w.WriteElementString("th","Weight");
				_w.WriteElementString("th","BMI");
				_w.WriteElementString("th","Blood Pressure");
				End("tr");
				End("thead");
				Start("tbody");
				for(int i=0;i<listVitalSignsFiltered.Count;i++) {
					Vitalsign vitalsign=listVitalSignsFiltered[i];
					Start("tr");
					if(vitalsign.DateTaken.Year<1880) {
						_w.WriteElementString("td","");
					}
					else {
						DateText("td",vitalsign.DateTaken);
					}
					if(vitalsign.Height>0) {
						_w.WriteElementString("td",GetMeasureText(vitalsign.Height)+" in");
					}
					else {
						_w.WriteElementString("td","");
					}
					if(vitalsign.Weight>0) {
						_w.WriteElementString("td",GetMeasureText(vitalsign.Weight)+" lbs");
					}
					else {
						_w.WriteElementString("td","");
					}
					float bmi=Vitalsigns.CalcBMI(vitalsign.Weight,vitalsign.Height);//will be 0 if either wight is 0 or height is 0.
					if(bmi>0) {
						_w.WriteElementString("td",bmi.ToStringNetFx("f1",CultureInfo.InvariantCulture)+" kg/m2");
					}
					else {
						_w.WriteElementString("td","");
					}
					if(vitalsign.BpSystolic>0 && vitalsign.BpDiastolic>0) {
						_w.WriteElementString("td",vitalsign.BpSystolic.ToString("f0")+"/"+vitalsign.BpDiastolic.ToString("f0"));
					}
					else {
						_w.WriteElementString("td","");
					}
					End("tr");
				}
				End("tbody");
				End("table");
			}
			else {
				_w.WriteString(GetTextNone(hasVitalSign));
			}
			End("text");
			if(!hasVitalSign) {
				GenerateCcdEntryNotIncluded("organizer","CLUSTER","2.16.840.1.113883.10.20.22.4.26","2.16.840.1.113883.10.20.22.4.27");
			}
			else if(listVitalSignsFiltered.Count==0) {//If there are no entries in the filtered list, then we want to add a dummy entry since at least one is required.
				Vitalsign viS=new Vitalsign();
				listVitalSignsFiltered.Add(viS);
			}
			for(int i=0;i<listVitalSignsFiltered.Count;i++) {//Fill Vital Signs Info
				Vitalsign vitalsign=listVitalSignsFiltered[i];
				Start("entry","typeCode","DRIV");
				Start("organizer","classCode","CLUSTER","moodCode","EVN");
				_w.WriteComment("Vital Signs Organizer template");//Vital Signs Organizer
				TemplateId("2.16.840.1.113883.10.20.22.4.26");
				Guid();
				StartAndEnd("code","code","46680005","codeSystem",strCodeSystemSnomed,"codeSystemName",strCodeSystemNameSnomed,"displayName","Vital signs");
				StartAndEnd("statusCode","code","completed");
				if(vitalsign.DateTaken.Year<1880) {
					StartAndEnd("effectiveTime","nullFlavor","UNK");
				}
				else {
					DateElement("effectiveTime",vitalsign.DateTaken);
				}
				GenerateCcdVitalSign("8302-2","Height",vitalsign.DateTaken,vitalsign.Height,GetMeasureText(vitalsign.Height),"[in_i]");
				GenerateCcdVitalSign("3141-9","Weight Measured",vitalsign.DateTaken,vitalsign.Weight,GetMeasureText(vitalsign.Weight),"[lb_av]");
				float bmi=Vitalsigns.CalcBMI(vitalsign.Weight,vitalsign.Height);//will be 0 if either wight is 0 or height is 0.
				GenerateCcdVitalSign("39156-5","BMI (Body Mass Index)",vitalsign.DateTaken,bmi,bmi.ToStringNetFx("f1",CultureInfo.InvariantCulture),"kg/m2");
				GenerateCcdVitalSign("8480-6","BP Systolic",vitalsign.DateTaken,vitalsign.BpSystolic,vitalsign.BpSystolic.ToString(CultureInfo.InvariantCulture),"mm[Hg]");
				GenerateCcdVitalSign("8462-4","BP Diastolic",vitalsign.DateTaken,vitalsign.BpDiastolic,vitalsign.BpDiastolic.ToString(CultureInfo.InvariantCulture),"mm[Hg]");
				End("organizer");
				End("entry");
			}
			End("section");
			End("component");
		}

		///<summary>A height or a weight as it stands in the chart: two decimals at most, a tie away from zero, no zeros at the end, a point as the decimal sign.  Rounded from the
		///decimal digits: the nearest binary number to 70.015 is less than that, and would be rounded down.</summary>
		private static string GetMeasureText(float value) {
			//"R" is the shortest text that is this number and no other, which is how it was typed.
			if(!decimal.TryParse(value.ToStringNetFx("R",CultureInfo.InvariantCulture),NumberStyles.Float,CultureInfo.InvariantCulture,out decimal measure)) {
				return value.ToStringNetFx("0.##",CultureInfo.InvariantCulture);//Too large for a decimal number.
			}
			return Math.Round(measure,2,MidpointRounding.AwayFromZero).ToString("0.##",CultureInfo.InvariantCulture);
		}

		///<summary>Helper for GenerateCcdSectionVitalSigns(). Writes on observation. 
		///Allowed vital sign observation template LOINC codes (strLoincObservationCode):
		///9279-1		Respiratory Rate
		///8867-4		Heart Rate
		///2710-2		O2 % BldC Oximetry,
		///8480-6		BP Systolic
		///8462-4		BP Diastolic
		///8310-5		Body Temperature,
		///8302-2		Height
		///8306-3		Height (Lying)
		///8287-5		Head Circumference,
		///3141-9		Weight Measured
		///39156-5	BMI (Body Mass Index)
		///3140-1 BSA (Body Surface Area)</summary>
		private void GenerateCcdVitalSign(string strLoincObservationCode,string name,DateTime dateTimeObservation,float observationValue,string observationText,string observationUnits) {
			Start("component");
			Start("observation","classCode","OBS","moodCode","EVN");
			_w.WriteComment("Vital Sign Observation template");//Vital Sign Observation Section
			TemplateId("2.16.840.1.113883.10.20.22.4.27");
			Guid();
			StartAndEnd("code","code",strLoincObservationCode,"codeSystem",strCodeSystemLoinc,"codeSystemName",strCodeSystemNameLoinc,"displayName",name);
			StartAndEnd("statusCode","code","completed");//Allowed values: completed.
			if(dateTimeObservation.Year<1880) {
				StartAndEnd("effectiveTime","nullFlavor","UNK");
			}
			else {
				DateElement("effectiveTime",dateTimeObservation);
			}
			Start("value");
			_w.WriteAttributeString("xsi","type",null,"PQ");
			if(observationValue==0) {
				Attribs("nullFlavor","UNK");
			}
			else {
				Attribs("value",observationText,"unit",observationUnits);
			}
			End("value");
			End("observation");
			End("component");
		}

		///<summary>Helper for GenerateCCD(). Builds an "id" element and writes a random 32 character alpha-numeric string into the "root" attribute.</summary>
		private void Id() {
			string id=MiscUtils.CreateRandomAlphaNumericString(32);
			while(_hashCcdIds.Contains(id)) {
				id=MiscUtils.CreateRandomAlphaNumericString(32);
			}
			_hashCcdIds.Add(id);
			StartAndEnd("id","root",id);
		}

		///<summary>Helper for GenerateCCD(). Builds an "id" element and writes a 36 character GUID string into the "root" attribute.
		///An example of how the uid might look: "20cf14fb-B65c-4c8c-A54d-b0cca834C18c"</summary>
		private void Guid() {
			Guid uuid=System.Guid.NewGuid();
			while(_hashCcdGuids.Contains(uuid.ToString())) {
				uuid=System.Guid.NewGuid();
			}
			_hashCcdGuids.Add(uuid.ToString());
			StartAndEnd("id","root",uuid.ToString());
		}

		///<summary>The OID that is set up for the patients of this practice.  "" without one.  HL7 messages use the same one, so none is made up here.</summary>
		private static string GetPatientOid() {
			return (OIDInternals.GetForType(IdentifierType.Patient)?.IDRoot??"").Trim();
		}

		///<summary>Helper for GenerateCCD().  A provider's id.  Without an NPI it says so.</summary>
		private void NpiId(string npi,bool isRootFirst) {
			const string root="2.16.840.1.113883.4.6";
			if(string.IsNullOrWhiteSpace(npi)) {
				StartAndEnd("id","nullFlavor","UNK","root",root);
			}
			else if(isRootFirst) {
				StartAndEnd("id","root",root,"extension",npi);
			}
			else {
				StartAndEnd("id","extension",npi,"root",root);
			}
		}

		///<summary>Helper for GenerateCCD().</summary>
		private void TemplateId(string rootNumber) {
			_w.WriteStartElement("templateId");
			_w.WriteAttributeString("root",rootNumber);
			_w.WriteEndElement();
		}

		///<summary>Helper for GenerateCCD().</summary>
		private void TemplateId(string rootNumber,string authorityName) {
			_w.WriteStartElement("templateId");
			_w.WriteAttributeString("root",rootNumber);
			_w.WriteAttributeString("assigningAuthorityName",authorityName);
			_w.WriteEndElement();
		}

		///<summary>Helper for GenerateCCD().  Performs a WriteStartElement, followed by any attributes.  Attributes must be in pairs: name, value.</summary>
		private void Start(string elementName,params string[] attributes) {
			_w.WriteStartElement(elementName);
			for(int i=0;i<attributes.Length;i+=2) {
				_w.WriteAttributeString(attributes[i],attributes[i+1]);
			}
		}

		///<summary>Helper for GenerateCCD().  Performs a WriteEndElement.  The specified elementName is for readability only.</summary>
		private void End(string elementName) {
			_w.WriteEndElement();
		}

		///<summary>Helper for GenerateCCD().  Performs a WriteStartElement, followed by any attributes, followed by a WriteEndElement.  Attributes must be in pairs: name, value.</summary>
		private void StartAndEnd(string elementName,params string[] attributes) {
			_w.WriteStartElement(elementName);
			for(int i=0;i<attributes.Length;i+=2) {
				_w.WriteAttributeString(attributes[i],attributes[i+1]);
			}
			_w.WriteEndElement();
		}

		///<summary>Helper for GenerateCCD().  Performs a WriteAttributeString for each attribute.  Attributes must be in pairs: name, value.</summary>
		private void Attribs(params string[] attributes) {
			for(int i=0;i<attributes.Length;i+=2) {
				_w.WriteAttributeString(attributes[i],attributes[i+1]);
			}
		}

		///<summary>Use for HTML tables. Writes the element strElement name and writes the dateTime string in the required date format.  Will not write if year is before 1880.</summary>
		private void DateText(string strElementName,DateTime dateTime) {
			Start(strElementName);
			if(dateTime.Year>1880) {
				_w.WriteString(dateTime.ToString("yyyyMMdd"));
			}
			End(strElementName);
		}

		///<summary>Use for XML. Writes the element strElement name and writes the dateTime in the required date format into the value attribute.
		///Will write nullFlavor="UNK" instead of value if year is before 1880.</summary>
		private void DateElement(string strElementName,DateTime dateTime) {
			Start(strElementName);
			if(dateTime.Year<1880) {
				Attribs("nullFlavor","UNK");
			}
			else {
				Attribs("value",dateTime.ToString("yyyyMMdd"));
			}
			End(strElementName);
		}

		///<summary>Writes the element strElement name and writes the dateTime in the required date format into the value attribute.
		///Will write nullFlavor="UNK" instead of value if year is before 1880.</summary>
		private void TimeElement(string strElementName,DateTime dateTime) {
			Start(strElementName);
			if(dateTime.Year<1880) {
				Attribs("nullFlavor","UNK");
			}
			else {
				Attribs("value",dateTime.ToString("yyyyMMddHHmmsszzz").Replace(":",""));
			}
			End(strElementName);
		}

		private void AddressUnitedStates(string strAddress1,string strAddress2,string strCity,string strState) {
			Start("addr","use","HP");
			_w.WriteElementString("streetAddressLine",strAddress1);
			if(strAddress2!="") {
				_w.WriteElementString("streetAddressLine",strAddress2);
			}
			_w.WriteElementString("city",strCity);
			_w.WriteElementString("state",strState);
			_w.WriteElementString("country","United States");
			End("addr");
		}

		///<summary>Does validation on the filtered lists. NEEDS TO BE ENHANCED.
		///The listWarnings cannot be null. Adds warnings to listWarnings. Warnings can be duplicated.</summary>
		private static string ValidateAll(Patient pat,DateTime date,List<string> listWarnings) {
			string err="";
			if(GetPatientOid()=="") {
				listWarnings.Add(GetWarningNoPatientOid());
			}
			err=err+NewLineHelper(ValidateSettings());
			err=err+NewLineHelper(ValidatePatient(pat));
			err=err+NewLineHelper(ValidateAllergy(pat,listWarnings));
			err=err+NewLineHelper(ValidateEncounter(pat,date,listWarnings));
			err=err+NewLineHelper(ValidateFunctionalStatus(pat,listWarnings));
			err=err+NewLineHelper(ValidateImmunization(pat,listWarnings));
			err=err+NewLineHelper(ValidateLabResults(pat,listWarnings));
			err=err+NewLineHelper(ValidateMedication(pat,listWarnings));
			err=err+NewLineHelper(ValidatePlanOfCare(pat,date,listWarnings));
			err=err+NewLineHelper(ValidateProblem(pat,listWarnings));
			err=err+NewLineHelper(ValidateProcedure(pat,date,listWarnings));
			err=err+NewLineHelper(ValidateSocialHistory(pat,listWarnings));
			err=err+ValidateVitalsSign(pat,date);
			return err;
		}

		private static string GetWarningNoPatientOid() {
			return Lans.g("EhrCCD","No OID is set up for patients, so the receiver cannot recognize the patient by the patient number.  Set one up in Setup | Chart | EHR | Internal OID Registry.");
		}

		///<summary>For an export of many patients: the warnings of the next document without the one about the OID for patients, once that was shown.  It is about the setup, the same for every patient.</summary>
		public static string GetWarningsForNextPatient(string warnings,ref bool isOidWarningShown) {
			string[] arrayWarnings=(warnings??"").Split(new[] { "\r\n" },StringSplitOptions.None);
			string warningOid=GetWarningNoPatientOid();
			if(!arrayWarnings.Contains(warningOid)) {
				return warnings??"";
			}
			if(!isOidWarningShown) {
				isOidWarningShown=true;
				return warnings;
			}
			return string.Join("\r\n",arrayWarnings.Where(x => x!=warningOid));
		}

		private static string NewLineHelper(string error) {
			if(error!="") {
				return error+="\r\n";
			}
			return error;
		}

		///<summary>Checks data values for preferences and provider information to ensure required data is available for CCD creation.
		///Returns empty string if no errors, otherwise returns a string containing error messages.</summary>
		public static string ValidateSettings() {
			string strErrors="";
			if(PrefC.GetString(PrefName.PracticeTitle).Trim()=="") {
				if(strErrors!="") {
					strErrors+="\r\n";
				}
				strErrors+="Missing practice title.";
			}
			if(PrefC.GetString(PrefName.PracticePhone).Trim()=="") {
				if(strErrors!="") {
					strErrors+="\r\n";
				}
				strErrors+="Missing practice phone.";
			}
			if(PrefC.GetString(PrefName.PracticeAddress).Trim()=="") {
				if(strErrors!="") {
					strErrors+="\r\n";
				}
				strErrors+="Missing practice address line 1.";
			}
			if(PrefC.GetString(PrefName.PracticeCity).Trim()=="") {
				if(strErrors!="") {
					strErrors+="\r\n";
				}
				strErrors+="Missing practice city.";
			}
			if(PrefC.GetString(PrefName.PracticeST).Trim().Length!=2) {
				if(strErrors!="") {
					strErrors+="\r\n";
				}
				strErrors+="Invalid practice state.  Must be two letters.";
			}
			Provider provDefault=Providers.GetProv(PrefC.GetLong(PrefName.PracticeDefaultProv));
			if(provDefault.FName.Trim()=="" && !provDefault.IsNotPerson) {//Have a first name and is a person.
				if(strErrors!="") {
					strErrors+="\r\n";
				}
				strErrors+="Missing provider "+provDefault.Abbr+" first name.";
			}
			if(provDefault.LName.Trim()=="") {
				if(strErrors!="") {
					strErrors+="\r\n";
				}
				strErrors+="Missing provider "+provDefault.Abbr+" last name.";
			}
			if(provDefault.NationalProvID.Trim()=="") {
				if(strErrors!="") {
					strErrors+="\r\n";
				}
				strErrors+="Missing provider "+provDefault.Abbr+" NPI.";
			}
			if(!Snomeds.HasCodes()) {
				//TODO: We need to replace this check with a more extensive check which validates the SNOMED codes that will actually go out on the CCD to ensure they are in our database.
				//One way a SNOMED code could get into the patinet record without being in the snomed table, would be via an imported CCD. We might get around this issue by simply
				//exporting the code without the description, because the descriptions are usually optional.
				if(strErrors!="") {
					strErrors+="\r\n";
				}
				strErrors+="Missing SNOMED codes.  Go to Setup | Chart | EHR | Code System Importer to download.";
			}
			if(!Cvxs.HasCodes()) {
				//TODO: We need to replace this check with a more extensive check which validates the CVX codes that will actually go out on the CCD to ensure they are in our database.
				//One way a CVX code could get into the patinet record without being in the snomed table, would be via an imported CCD. We might get around this issue by simply
				//exporting the code without the description, because the descriptions are usually optional.
				if(strErrors!="") {
					strErrors+="\r\n";
				}
				strErrors+="Missing CVX codes.  Go to Setup | Chart | EHR | Code System Importer to download.";
			}
			return strErrors;
		}

		///<summary>Checks data values for pat as well as primary provider information to ensure required data is available for CCD creation.
		///Returns empty string if no errors, otherwise returns a string containing error messages.</summary>
		public static string ValidatePatient(Patient pat) {
			string strErrors="";
			if(pat.PriProv==0) {//this should never happen
				if(strErrors!="") {
					strErrors+="\r\n";
				}
				strErrors+="Primary provider must be set.";
			}
			if(pat.FName.Trim()=="") {
				if(strErrors!="") {
					strErrors+="\r\n";
				}
				strErrors+="Missing patient first name.";
			}
			if(pat.LName.Trim()=="") {
				if(strErrors!="") {
					strErrors+="\r\n";
				}
				strErrors+="Missing patient last name.";
			}
			if(pat.Address.Trim()=="") {
				if(strErrors!="") {
					strErrors+="\r\n";
				}
				strErrors+="Missing patient address line 1.";
			}
			if(pat.City.Trim()=="") {
				if(strErrors!="") {
					strErrors+="\r\n";
				}
				strErrors+="Missing patient city.";
			}
			if(pat.State.Trim().Length!=2) {
				if(strErrors!="") {
					strErrors+="\r\n";
				}
				strErrors+="Invalid patient state.  Must be two letters.";
			}
			if(pat.IsBirthdateTold && pat.Birthdate.Year<1880) {//not told to this user: GenerateCCD asks for it, and checks it then
				if(strErrors!="") {
					strErrors+="\r\n";
				}
				strErrors+="Missing patient birth date.";
			}
			if(pat.HmPhone.Trim()=="" && pat.WirelessPhone.Trim()=="" && pat.WkPhone.Trim()=="") {
				if(strErrors!="") {
					strErrors+="\r\n";
				}
				strErrors+="Missing patient phone. Must have home, wireless, or work phone.";
			}
			if(PrefC.HasClinicsEnabled && pat.ClinicNum!=0) {
				Clinic clinic=Clinics.GetClinic(pat.ClinicNum);
				if(clinic.Description.Trim()=="") {
					if(strErrors!="") {
						strErrors+="\r\n";
					}
					strErrors+="Missing clinic description.";
				}
				if(clinic.Phone.Trim()=="") {
					if(strErrors!="") {
						strErrors+="\r\n";
					}
					strErrors+="Missing clinic '"+clinic.Description+"' phone.";
				}
				if(clinic.Address.Trim()=="") {
					if(strErrors!="") {
						strErrors+="\r\n";
					}
					strErrors+="Missing clinic '"+clinic.Description+"' address line 1.";
				}
				if(clinic.City.Trim()=="") {
					if(strErrors!="") {
						strErrors+="\r\n";
					}
					strErrors+="Missing clinic '"+clinic.Description+"' city.";
				}
				if(clinic.State.Trim().Length!=2) {
					if(strErrors!="") {
						strErrors+="\r\n";
					}
					strErrors+="Invalid clinic '"+clinic.Description+"' state.  Must be two letters.";
				}
			}
			Provider provPractice=Providers.GetProv(PrefC.GetLong(PrefName.PracticeDefaultProv));
			if(provPractice.FName.Trim()=="" && !provPractice.IsNotPerson) {
				if(strErrors!="") {
					strErrors+="\r\n";
				}
				strErrors+="Missing provider "+provPractice.Abbr+" first name.";
			}
			if(provPractice.LName.Trim()=="") {
				if(strErrors!="") {
					strErrors+="\r\n";
				}
				strErrors+="Missing provider "+provPractice.Abbr+" last name.";
			}
			if(provPractice.NationalProvID.Trim()=="") {
				if(strErrors!="") {
					strErrors+="\r\n";
				}
				strErrors+="Missing provider "+provPractice.Abbr+" NPI.";
			}
			if(pat.PriProv>0 && pat.PriProv!=PrefC.GetLong(PrefName.PracticeDefaultProv)) {
				Provider provPri=Providers.GetProv(pat.PriProv);
				if(provPri.FName.Trim()=="" && !provPri.IsNotPerson) {
					if(strErrors!="") {
						strErrors+="\r\n";
					}
					strErrors+="Missing provider "+provPri.Abbr+" first name.";
				}
				if(provPri.LName.Trim()=="") {
					if(strErrors!="") {
						strErrors+="\r\n";
					}
					strErrors+="Missing provider "+provPri.Abbr+" last name.";
				}
				if(provPri.NationalProvID.Trim()=="") {
					if(strErrors!="") {
						strErrors+="\r\n";
					}
					strErrors+="Missing provider "+provPri.Abbr+" NPI.";
				}
			}
			return strErrors;
		}

		///<summary>What the readable part of an empty section says: the chart cannot tell "none" from "never asked".  hasSection is false when the section was left out of this document.</summary>
		private static string GetTextEmpty(bool hasSection) {
			return hasSection ? "None recorded" : "Not included in this document";
		}

		///<summary>As GetTextEmpty, for a section of what the practice itself does.</summary>
		private static string GetTextNone(bool hasSection) {
			return hasSection ? "None" : GetTextEmpty(false);
		}

		///<summary>The nullFlavor of what is left out of a document (masked): the sender has not provided it.  Not NI, which would say that the chart was looked up.</summary>
		private const string NOT_INCLUDED="MSK";

		///<summary>Helper for GenerateCCD().  The entry that the standard requires in a section that was left out of this document.  It says nothing about what the chart holds.</summary>
		private void GenerateCcdEntryNotIncluded(string element,string classCode,string templateId,string templateIdObservation="") {
			Start("entry","typeCode","DRIV");
			Start(element,"classCode",classCode,"moodCode","EVN","nullFlavor",NOT_INCLUDED);
			if(element=="substanceAdministration") {
				Attribs("negationInd","false");
			}
			TemplateId(templateId);
			StartAndEnd("id","nullFlavor",NOT_INCLUDED);
			if(element!="substanceAdministration") {
				StartAndEnd("code","nullFlavor",NOT_INCLUDED);
			}
			if(element!="encounter") {
				StartAndEnd("statusCode","code","completed");
			}
			StartAndEnd("effectiveTime","nullFlavor",NOT_INCLUDED);
			if(element=="substanceAdministration") {
				Start("consumable");
				Start("manufacturedProduct","classCode","MANU");
				TemplateId("2.16.840.1.113883.10.20.22.4.54");//Immunization Medication Information
				Start("manufacturedMaterial");
				StartAndEnd("code","nullFlavor",NOT_INCLUDED);
				End("manufacturedMaterial");
				End("manufacturedProduct");
				End("consumable");
			}
			if(templateIdObservation!="") {
				Start("component");
				Start("observation","classCode","OBS","moodCode","EVN","nullFlavor",NOT_INCLUDED);
				TemplateId(templateIdObservation);
				StartAndEnd("id","nullFlavor",NOT_INCLUDED);
				StartAndEnd("code","nullFlavor",NOT_INCLUDED);
				StartAndEnd("statusCode","code","completed");
				StartAndEnd("effectiveTime","nullFlavor",NOT_INCLUDED);
				ValueNoCode("PQ",NOT_INCLUDED,"");
				End("observation");
				End("component");
			}
			End(element);
			End("entry");
		}

		///<summary>Helper for GenerateCCD().  A code element without a code, with the words of the chart when there are any.</summary>
		private void CodeNoCode(string text) {
			Start("code","nullFlavor","UNK");
			if(!string.IsNullOrWhiteSpace(text)) {
				_w.WriteElementString("originalText",text);
			}
			End("code");
		}

		private const string CODES_OF_THE_PRACTICE="Practice's own codes";

		///<summary>Helper for GenerateCCD().  The attributes and the content of a code or value element whose code is not one of the code system that the standard wants there: no code of that system (nullFlavor
		///OTH), the words, and each code as a translation (without the OID of a system that has none).  Without any code at all, unknown (UNK) and the words.  "" writes no words.</summary>
		private void GenerateCcdOtherCode(string text,params (string codeSystem,string codeSystemName,string code,string name)[] arrayCodes) {
			bool hasCode=arrayCodes!=null && arrayCodes.Length>0;
			Attribs("nullFlavor",hasCode ? "OTH" : "UNK");
			if(!string.IsNullOrWhiteSpace(text)) {
				_w.WriteElementString("originalText",text);
			}
			for(int i=0;hasCode && i<arrayCodes.Length;i++) {
				Start("translation","code",arrayCodes[i].code);
				if(!string.IsNullOrWhiteSpace(arrayCodes[i].name)) {
					Attribs("displayName",arrayCodes[i].name);
				}
				if(arrayCodes[i].codeSystem!="") {
					Attribs("codeSystem",arrayCodes[i].codeSystem);
				}
				if(!string.IsNullOrWhiteSpace(arrayCodes[i].codeSystemName)) {
					Attribs("codeSystemName",arrayCodes[i].codeSystemName);
				}
				End("translation");
			}
		}

		///<summary>For a code that names its system the way the program does (encounters, results of an assessment).  Without a code nothing but that it is unknown.</summary>
		private void GenerateCcdOtherCode(string codeSystem,string code) {
			if(string.IsNullOrWhiteSpace(code)) {
				GenerateCcdOtherCode("");
				return;
			}
			GenerateCcdOtherCode(GetCodeName(codeSystem,code),(GetOid(codeSystem),codeSystem,code,GetCodeDescription(codeSystem,code)));
		}

		///<summary>"" for a system that is not known.</summary>
		private static string GetOid(string codeSystem) {
			switch(codeSystem) {
				case "SNOMEDCT":
					return strCodeSystemSnomed;
				case "CDT":
					return strCodeSystemCdt;
				case "CPT":
					return strCodeSystemCpt4;
				case "HCPCS":
					return "2.16.840.1.113883.6.285";
				case "LOINC":
					return strCodeSystemLoinc;
				case "ICD10CM":
					return "2.16.840.1.113883.6.90";
				case "ICD9CM":
					return "2.16.840.1.113883.6.103";
				default:
					return "";
			}
		}

		///<summary>The ICD codes of a problem that has no SNOMED CT code.  Empty without any.</summary>
		private static (string codeSystem,string codeSystemName,string code,string name)[] GetProblemCodesIcd(Disease disease) {
			DiseaseDef diseaseDef=DiseaseDefs.GetItem(disease.DiseaseDefNum);
			List<(string,string,string,string)> listCodes=new List<(string,string,string,string)>();
			if(!string.IsNullOrWhiteSpace(diseaseDef?.Icd10Code)) {
				listCodes.Add((GetOid("ICD10CM"),"ICD10CM",diseaseDef.Icd10Code,Icd10s.GetByCode(diseaseDef.Icd10Code)?.Description));
			}
			if(!string.IsNullOrWhiteSpace(diseaseDef?.ICD9Code)) {
				listCodes.Add((GetOid("ICD9CM"),"ICD9CM",diseaseDef.ICD9Code,ICD9s.GetByCode(diseaseDef.ICD9Code)?.Description));
			}
			return listCodes.ToArray();
		}

		///<summary>Helper for GenerateCCD().  The code, and its name when the practice's list has it: a received record may have brought another one.</summary>
		private void AttribsSnomed(string snomedCode,bool isNameFirst) {
			string description=Snomeds.GetByCode(snomedCode)?.Description;
			bool hasName=!string.IsNullOrWhiteSpace(description);
			Attribs("code",snomedCode);
			if(hasName && isNameFirst) {
				Attribs("displayName",description);
			}
			Attribs("codeSystem",strCodeSystemSnomed,"codeSystemName",strCodeSystemNameSnomed);
			if(hasName && !isNameFirst) {
				Attribs("displayName",description);
			}
		}

		///<summary>Helper for GenerateCCD().  The attributes of a code or value element: the code and its name, when there is one.  codeSystemName can be "".</summary>
		private void AttribsCode(string code,string codeSystem,string codeSystemName,string name) {
			Attribs("code",code);
			if(!string.IsNullOrWhiteSpace(name)) {
				Attribs("displayName",name);
			}
			Attribs("codeSystem",codeSystem);
			if(codeSystemName!="") {
				Attribs("codeSystemName",codeSystemName);
			}
		}

		///<summary>The end that a coded entry can give.  None (unknown) for a date before the start, which stays in the readable part as it was written down.</summary>
		private static DateTime GetDateStop(DateTime dateStart,DateTime dateStop) {
			return dateStop.Date<dateStart.Date ? DateTime.MinValue : dateStop;
		}

		///<summary>Adds a warning when the reader of the document will see a code only.</summary>
		private static void WarnCodeWithoutName(string codeSystem,string code,List<string> listWarnings) {
			if(!string.IsNullOrWhiteSpace(code) && GetCodeDescription(codeSystem,code)=="") {
				listWarnings.Add(Lans.g("EhrCCD","Code without a name, because it is not in the list of codes")+": "+(codeSystem+" "+code).Trim());
			}
		}

		///<summary>READS-CLINICAL: through the OpenPMS API the codes of a section are asked for at once, before each is looked up.  The other code systems have no such question, and are asked code by code.</summary>
		private static void PrepareCodes(IEnumerable<(string codeSystem,string code)> codes) {
			if(!Api.ApiRouting.IsReadRouted(Api.ApiArea.Clinical)) {
				return;
			}
			ILookup<string,string> lookupCodes=codes.ToLookup(x => x.codeSystem??"",x => x.code);
			Api.SetupLists.CodeSystemReads.Prepare<Snomed>(lookupCodes["SNOMEDCT"],x => new Api.Rows.SnomedFilter { SnomedCodes=x },x => x.SnomedCode);
			Api.SetupLists.CodeSystemReads.Prepare<Loinc>(lookupCodes["LOINC"],x => new Api.Rows.LoincFilter { LoincCodes=x },x => x.LoincCode);
			Api.SetupLists.CodeSystemReads.Prepare<Icd10>(lookupCodes["ICD10CM"],x => new Api.Rows.Icd10Filter { Icd10Codes=x },x => x.Icd10Code);
		}

		private static void PrepareCodes(List<Disease> listDiseases) {
			PrepareCodes(listDiseases.ConvertAll(x => ("SNOMEDCT",GetProblemCode(x))).Concat(listDiseases.ConvertAll(x => ("ICD10CM",DiseaseDefs.GetItem(x.DiseaseDefNum)?.Icd10Code))));
		}

		///<summary>The code's name in the practice's list of that code system.  "" when it is not there.</summary>
		private static string GetCodeDescription(string codeSystem,string code) {
			string description=null;
			switch(codeSystem) {
				case "SNOMEDCT":
					description=Snomeds.GetByCode(code)?.Description;
					break;
				case "CDT":
					description=ProcedureCodes.GetProcCode(code)?.Descript;
					break;
				case "CPT":
					description=Cpts.GetByCode(code)?.Description;
					break;
				case "HCPCS":
					description=Hcpcses.GetByCode(code)?.DescriptionShort;
					break;
				case "LOINC":
					description=Loincs.GetByCode(code)?.NameLongCommon;
					break;
				case "ICD10CM":
					description=Icd10s.GetByCode(code)?.Description;
					break;
				case "ICD9CM":
					description=ICD9s.GetByCode(code)?.Description;
					break;
			}
			return description??"";
		}

		///<summary>A code with its name from the practice's list of that code system.  One that has no name there, by itself.  "" without a code.</summary>
		private static string GetCodeName(string codeSystem,string code) {
			if(string.IsNullOrWhiteSpace(code)) {
				return "";
			}
			string description=GetCodeDescription(codeSystem,code);
			string name=codeSystem=="SNOMEDCT" ? code : (codeSystem+" "+code).Trim();
			return string.IsNullOrWhiteSpace(description) ? name : name+" - "+description;
		}

		private const string VACCINE_WITHOUT_A_NAME="Vaccine without a name";

		///<summary>By its code in the practice's list of vaccine codes, else as the practice calls it.  Never empty.  cvxCode is "" without one.</summary>
		private static string GetVaccineName(VaccinePat vaccinePat,out string cvxCode) {
			cvxCode="";
			VaccineDef vaccineDef=vaccinePat.VaccineDefNum==0 ? null : VaccineDefs.GetOne(vaccinePat.VaccineDefNum);//Null when it was deleted from the list of vaccines.
			if(vaccineDef==null) {
				return vaccinePat.VaccineDefNum==0 && vaccinePat.CompletionStatus==VaccineCompletionStatus.NotAdministered ? "No vaccine administered" : VACCINE_WITHOUT_A_NAME;
			}
			string description="";
			if(!string.IsNullOrWhiteSpace(vaccineDef.CVXCode)) {
				cvxCode=vaccineDef.CVXCode;
				description=Cvxs.GetOneFromDb(cvxCode)?.Description;
			}
			return new[] { description,vaccineDef.VaccineName }.FirstOrDefault(x => !string.IsNullOrWhiteSpace(x))??VACCINE_WITHOUT_A_NAME;
		}

		///<summary>Never empty.  procCode is "" when the procedure's code is gone.  codeSystem is "" for a code that others do not know, such as one of the practice's own.</summary>
		private static string GetProcedureName(Procedure procedure,out string procCode,out string codeSystem,out string codeSystemName) {
			ProcedureCode procedureCode=ProcedureCodes.GetProcCode(procedure.CodeNum);
			procCode=string.IsNullOrWhiteSpace(procedureCode.ProcCode) ? "" : procedureCode.ProcCode;
			codeSystem="";
			codeSystemName="";
			string name=procedureCode.Descript;
			if(Regex.IsMatch(procCode,"^D[0-9]{4}$")) {//CDT code (ADA code)
				codeSystem=strCodeSystemCdt;
				codeSystemName=strCodeSystemNameCdt;
			}
			else if(Regex.IsMatch(procCode,"^[0-9]{5}$")) {//CPT-4 code (medical code)
				codeSystem=strCodeSystemCpt4;
				codeSystemName=strCodeSystemNameCpt4;
			}
			else if(procCode!="" && Hcpcses.GetByCode(procCode)!=null) {
				codeSystem=GetOid("HCPCS");
				codeSystemName="HCPCS";
			}
			else if(procCode!="") {//The SNOMED CT code system contains numerical codes which are between 6 and 18 digits in length as far as we know. Should not overlap CPT codes.
				Snomed snomed=Snomeds.GetByCode(procCode);
				if(snomed!=null) {
					codeSystem=strCodeSystemSnomed;
					codeSystemName=strCodeSystemNameSnomed;
					name=snomed.Description;
				}
			}
			return string.IsNullOrWhiteSpace(name) ? "Procedure without a name" : name;
		}

		///<summary>Helper for GenerateCCD().</summary>
		private void IntervalNoInformation(bool hasSection,bool hasHigh) {
			string nullFlavor=hasSection ? "UNK" : NOT_INCLUDED;
			Start("effectiveTime");
			_w.WriteAttributeString("xsi","type",null,"IVL_TS");
			StartAndEnd("low","nullFlavor",nullFlavor);
			if(hasHigh) {
				StartAndEnd("high","nullFlavor",nullFlavor);
			}
			End("effectiveTime");
		}

		///<summary>Helper for GenerateCCD().  A value without a code, with the words of the chart when there are any.</summary>
		private void ValueNoCode(string type,string nullFlavor,string text) {
			Start("value");
			_w.WriteAttributeString("xsi","type",null,type);
			Attribs("nullFlavor",nullFlavor);
			if(!string.IsNullOrWhiteSpace(text)) {
				_w.WriteElementString("originalText",text);
			}
			End("value");
		}

		private static bool IsSameName(string name1,string name2) {
			return string.Equals(name1.Trim(),name2.Trim(),StringComparison.OrdinalIgnoreCase);
		}

		///<summary>The allergy's definition.  One with a name in any case: when its row is gone, the document says that there is an allergy.</summary>
		private static AllergyDef GetAllergyDef(Allergy allergy) {
			AllergyDef allergyDef=_listAllergyDefsFiltered.Find(x => x.AllergyDefNum==allergy.AllergyDefNum)??new AllergyDef { UniiCode="" };
			if(string.IsNullOrWhiteSpace(allergyDef.Description)) {
				allergyDef.Description="Allergy without a name";
			}
			return allergyDef;
		}

		private static long GetRxCui(Medication medication) {
			return medication==null ? 0 : medication.RxCui;
		}

		///<summary>An allergy in the readable part: its name in the chart, the code that it has, and the medication when that is called otherwise.</summary>
		private static string GetSubstance(AllergyDef allergyDef) {
			Medication medication=Medications.GetMedication(allergyDef.MedicationNum);
			string medName=medication==null || string.IsNullOrWhiteSpace(medication.MedName) ? allergyDef.Description : medication.MedName;
			string substance=allergyDef.Description;
			List<string> listBeside=new List<string>();
			if(GetRxCui(medication)!=0) {
				if(IsSameName(medName,allergyDef.Description)) {
					substance=medication.RxCui+" - "+medName;
				}
				else {
					listBeside.Add(medication.RxCui+" - "+medName);
				}
				if(!string.IsNullOrWhiteSpace(allergyDef.UniiCode)) {
					listBeside.Add(strCodeSystemNameUnii+" "+allergyDef.UniiCode);
				}
			}
			else {
				if(!string.IsNullOrWhiteSpace(allergyDef.UniiCode)) {
					substance=allergyDef.UniiCode+" - "+allergyDef.Description;
				}
				if(!IsSameName(medName,allergyDef.Description)) {
					listBeside.Add(medName);
				}
			}
			return listBeside.Count==0 ? substance : substance+" ("+string.Join("; ",listBeside)+")";
		}

		///<summary>By the list of medications, else by the words of the patient's own row, else by its code.  Never empty.</summary>
		private static string GetMedicationName(MedicationPat medicationPat) {
			string name=Medications.GetNameOnly(medicationPat.MedicationNum);//"" without one, or when its row is gone.
			if(string.IsNullOrWhiteSpace(name)) {
				name=medicationPat.MedDescript;
			}
			if(string.IsNullOrWhiteSpace(name)) {
				name=medicationPat.RxCui==0 ? "Medication without a name" : strCodeSystemNameRxNorm+" "+medicationPat.RxCui;
			}
			return name;
		}

		///<summary>Never empty: a problem whose definition is gone goes by its note.  An "Other" has the patient's words, and no note of the staff.</summary>
		private static string GetProblemName(Disease disease) {
			string name=DiseaseDefs.GetItem(disease.DiseaseDefNum)?.DiseaseName;
			if(!string.IsNullOrWhiteSpace(name)) {
				return _patientsOwnWords==null ? name : _patientsOwnWords.GetProblemName(name,disease.PatNote);
			}
			return "Problem without a name"+(string.IsNullOrWhiteSpace(disease.PatNote) ? "" : " ("+disease.PatNote.Trim()+")");
		}

		///<summary>"" without one.</summary>
		private static string GetProblemCode(Disease disease) {
			string snomedCode=DiseaseDefs.GetItem(disease.DiseaseDefNum)?.SnomedCode;
			return string.IsNullOrWhiteSpace(snomedCode) ? "" : snomedCode;
		}

		///<summary>For the functional status: the code's own description when the practice has it.</summary>
		private static string GetProblemName(Disease disease,out string snomedCode) {
			snomedCode=GetProblemCode(disease);
			string description=snomedCode=="" ? "" : Snomeds.GetByCode(snomedCode)?.Description;
			return string.IsNullOrWhiteSpace(description) ? GetProblemName(disease) : description;
		}

		///<summary>A problem in a readable table: its code and its name.  Without a SNOMED CT code it has the ICD code, ICD-10 before ICD-9; without any, the name alone.</summary>
		private static string GetProblemText(Disease disease,string snomedCode,string problemName) {
			string code=snomedCode=="" ? GetProblemCodesIcd(disease).FirstOrDefault().code??"" : snomedCode;
			return code=="" ? problemName : code+" - "+problemName;
		}

		///<summary>The types that the Edit Problem window offers.  "" for another one, which a received document may have brought.</summary>
		private static string GetProblemTypeName(string snomedProblemType) {
			switch(snomedProblemType) {
				case "55607006":
					return "Problem";
				case "404684003":
					return "Finding";
				case "409586006":
					return "Complaint";
				case "282291009":
					return "Diagnosis";
				case "64572001":
					return "Condition";
				case "248536006":
					return "Functional Limitation";
				case "418799008":
					return "Symptom";
				default:
					return "";
			}
		}

		///<summary>Does validation on the filtered list. NEEDS TO BE ENHANCED.
		///The listWarnings cannot be null. Adds warnings to listWarnings. Warnings can be duplicated.</summary>
		private static string ValidateAllergy(Patient pat,List<string> listWarnings) {
			FilterAllergy(pat);
			for(int i=0;i<_listAllergiesFiltered.Count;i++) {
				AllergyDef allergyDef=_listAllergyDefsFiltered.Find(x => x.AllergyDefNum==_listAllergiesFiltered[i].AllergyDefNum);
				if(string.IsNullOrWhiteSpace(allergyDef?.Description)) {
					listWarnings.Add(Lans.g("EhrCCD","Allergy without a name, because it is no longer in the list of allergies")
						+(string.IsNullOrWhiteSpace(_listAllergiesFiltered[i].Reaction) ? "" : ": "+_listAllergiesFiltered[i].Reaction));
				}
				else if(allergyDef.MedicationNum!=0 && Medications.GetMedication(allergyDef.MedicationNum)==null) {
					listWarnings.Add(Lans.g("EhrCCD","Allergy whose medication is no longer in the list of medications")+": "+allergyDef.Description);
				}
			}
			return "";
		}

		///<summary>Every allergy of the patient, whatever its type and with or without a code: one that is left out reads as if there were none.</summary>
		private static void FilterAllergy(Patient patCur) {
			_listAllergiesFiltered=Allergies.Refresh(patCur.PatNum);
			_listAllergyDefsFiltered=AllergyDefs.GetMultAllergyDefs(_listAllergiesFiltered.ConvertAll(x => x.AllergyDefNum));
			PrepareCodes(_listAllergiesFiltered.ConvertAll(x => ("SNOMEDCT",x.SnomedReaction)));
		}

		///<summary>Does validation on the filtered list. NEEDS TO BE ENHANCED.
		///The listWarnings cannot be null. Adds warnings to listWarnings. Warnings can be duplicated.</summary>
		private static string ValidateEncounter(Patient pat,DateTime date,List<string> listWarnings) {
			FilterEncounter(pat,date);
			for(int i=0;i<_listEncountersFiltered.Count;i++) {
				if(_listEncountersFiltered[i].ProvNum!=0 && Providers.GetProv(_listEncountersFiltered[i].ProvNum)==null) {
					listWarnings.Add(Lans.g("EhrCCD","Encounter whose provider is no longer in the list of providers")+": "+_listEncountersFiltered[i].DateEncounter.ToShortDateString());
				}
				WarnCodeWithoutName(_listEncountersFiltered[i].CodeSystem,_listEncountersFiltered[i].CodeValue,listWarnings);
			}
			return "";
		}

		///<summary>Filters list of encounters. Also runs validation.</summary>
		private static void FilterEncounter(Patient patCur,DateTime date) {
			List<Encounter> listEncountersAll=Encounters.Refresh(patCur.PatNum);
			List<Encounter> listEncountersFiltered=new List<Encounter>();
			for(int i=0;i<listEncountersAll.Count;i++) {
				if(date!=DateTime.MinValue && listEncountersAll[i].DateEncounter.Date!=date.Date) {
					continue;//If there is a date restriction, then ignore encounters which are not on the given date.
				}
				listEncountersFiltered.Add(listEncountersAll[i]);
			}
			_listEncountersFiltered=listEncountersFiltered;
			PrepareCodes(listEncountersFiltered.ConvertAll(x => (x.CodeSystem,x.CodeValue)));
		}

		///<summary>Does validation on the filtered list. NEEDS TO BE ENHANCED.
		///The listWarnings cannot be null. Adds warnings to listWarnings. Warnings can be duplicated.</summary>
		private static string ValidateFunctionalStatus(Patient pat,List<string> listWarnings) {
			FilterFunctionalStatus(pat);
			AddWarningsProblemsWithoutAName(_listProblemsFuncFiltered,listWarnings);
			return "";
		}

		///<summary>READS-CLINICAL: read once for a document, two sections of which have problems.</summary>
		private static List<Disease> GetProblems(Patient patCur) {
			return Api.SetupLists.CodeSystemReads.GetWholeIfRemembering(() => Diseases.Refresh(patCur.PatNum))??Diseases.Refresh(patCur.PatNum);
		}

		///<summary>The functional and cognitive problems and results, whatever their type (diagnosis, finding, ...).</summary>
		private static void FilterFunctionalStatus(Patient patCur) {
			List<Disease> listProblemsAll=GetProblems(patCur);
			List<Disease> listProblemsFiltered=new List<Disease>();
			for(int i=0;i<listProblemsAll.Count;i++) {
				if(listProblemsAll[i].FunctionStatus==FunctionalStatus.Problem) {
					continue;//Is a standard problem, not a cognitive or functional problem.
				}
				listProblemsFiltered.Add(listProblemsAll[i]);
			}
			_listProblemsFuncFiltered=listProblemsFiltered;
			PrepareCodes(listProblemsFiltered);
		}

		///<summary>Does validation on the filtered list. NEEDS TO BE ENHANCED.
		///The listWarnings cannot be null. Adds warnings to listWarnings. Warnings can be duplicated.</summary>
		private static string ValidateImmunization(Patient pat,List<string> listWarnings) {
			FilterImmunization(pat);
			for(int i=0;i<_listVaccinePatsFiltered.Count;i++) {
				if(GetVaccineName(_listVaccinePatsFiltered[i],out string _)==VACCINE_WITHOUT_A_NAME) {
					listWarnings.Add(Lans.g("EhrCCD","Vaccine without a name, because it is not in the list of vaccines")+": "+_listVaccinePatsFiltered[i].DateTimeStart.ToShortDateString());
				}
			}
			return "";
		}

		///<summary>Filters list of vaccines. Also runs validation.</summary>
		private static void FilterImmunization(Patient patCur) {
			List<VaccinePat> listVaccinePatsAll=VaccinePats.Refresh(patCur.PatNum);
			List<VaccinePat> listVaccinePatsFiltered=new List<VaccinePat>();
			for(int i=0;i<listVaccinePatsAll.Count;i++) {
				//No Filters for this
				listVaccinePatsFiltered.Add(listVaccinePatsAll[i]);
			}
			_listVaccinePatsFiltered=listVaccinePatsFiltered;
		}

		///<summary>Does validation on the filtered list. NEEDS TO BE ENHANCED.
		///The listWarnings cannot be null. Adds warnings to listWarnings. Warnings can be duplicated.</summary>
		private static string ValidateMedication(Patient pat,List<string> listWarnings) {
			FilterMedication(pat);
			for(int i=0;i<_listMedPatsFiltered.Count;i++) {
				if(string.IsNullOrWhiteSpace(Medications.GetNameOnly(_listMedPatsFiltered[i].MedicationNum)) && string.IsNullOrWhiteSpace(_listMedPatsFiltered[i].MedDescript)) {
					listWarnings.Add(Lans.g("EhrCCD","Medication without a name")+(_listMedPatsFiltered[i].RxCui==0 ? "" : ": "+strCodeSystemNameRxNorm+" "+_listMedPatsFiltered[i].RxCui));
				}
			}
			return "";
		}

		///<summary>Filters list of medications. Also runs validation.</summary>
		private static void FilterMedication(Patient patCur) {
			List<MedicationPat> listMedPatsAll=MedicationPats.Refresh(patCur.PatNum,true);
			List<MedicationPat> listMedPatsFiltered=new List<MedicationPat>();
			for(int i=0;i<listMedPatsAll.Count;i++) {
				//No filters currently
				listMedPatsFiltered.Add(listMedPatsAll[i]);
			}
			_listMedPatsFiltered=listMedPatsFiltered;
		}

		///<summary>Does validation on the filtered list. NEEDS TO BE ENHANCED.</summary>
		private static string ValidatePlanOfCare(Patient pat,DateTime date,List<string> listWarnings) {
			FilterPlanOfCare(pat,date);
			for(int i=0;i<_listEhrCarePlansFiltered.Count;i++) {
				WarnCodeWithoutName("SNOMEDCT",_listEhrCarePlansFiltered[i].SnomedEducation,listWarnings);
			}
			return "";
		}

		///<summary>Filters list of care plans. Also runs validation.</summary>
		private static void FilterPlanOfCare(Patient patCur,DateTime date) {
			List<EhrCarePlan> listEhrCarePlansAll=EhrCarePlans.Refresh(patCur.PatNum);
			List<EhrCarePlan> listEhrCarePlansFiltered=new List<EhrCarePlan>();
			for(int i=0;i<listEhrCarePlansAll.Count;i++) {
				if(date!=DateTime.MinValue && listEhrCarePlansAll[i].DatePlanned.Date<date.Date) {
					continue;//Exclude care plans which are in the past if a date limitation is specified.
				}
				listEhrCarePlansFiltered.Add(listEhrCarePlansAll[i]);
			}
			_listEhrCarePlansFiltered=listEhrCarePlansFiltered;
			PrepareCodes(listEhrCarePlansFiltered.ConvertAll(x => ("SNOMEDCT",x.SnomedEducation)));
		}

		///<summary>Does validation on the filtered list. NEEDS TO BE ENHANCED.
		///The listWarnings cannot be null. Adds warnings to listWarnings. Warnings can be duplicated.</summary>
		private static string ValidateProblem(Patient pat,List<string> listWarnings) {
			FilterProblem(pat);
			for(int i=0;i<_listProblemsFiltered.Count;i++) {
				DiseaseDef diseaseDef=DiseaseDefs.GetItem(_listProblemsFiltered[i].DiseaseDefNum);//Uses cache.
				if(diseaseDef!=null && string.IsNullOrEmpty(diseaseDef.SnomedCode)) {
					//It is OK to add duplicate warnings here, because duplicates are removed later.
					listWarnings.Add(Lans.g("EhrCCD","Problem missing SNOMED CT Code")+": "+diseaseDef.DiseaseName+(diseaseDef.IsHidden?" (hidden)":""));
				}
			}
			AddWarningsProblemsWithoutAName(_listProblemsFiltered,listWarnings);
			//TODO: Add error validation
			return "";
		}

		private static void AddWarningsProblemsWithoutAName(List<Disease> listDiseases,List<string> listWarnings) {
			for(int i=0;i<listDiseases.Count;i++) {
				if(string.IsNullOrWhiteSpace(DiseaseDefs.GetItem(listDiseases[i].DiseaseDefNum)?.DiseaseName)) {
					listWarnings.Add(Lans.g("EhrCCD","Problem without a name, because it is no longer in the list of problems")
						+(string.IsNullOrWhiteSpace(listDiseases[i].PatNote) ? "" : ": "+listDiseases[i].PatNote.Trim()));
				}
			}
		}

		///<summary>The standard problems, whatever their type (diagnosis, finding, ...).</summary>
		private static void FilterProblem(Patient patCur) {
			List<Disease> listProblemsAll=GetProblems(patCur);
			List<Disease> listProblemsFiltered=new List<Disease>();
			for(int i=0;i<listProblemsAll.Count;i++) {
				if(listProblemsAll[i].FunctionStatus!=FunctionalStatus.Problem) {
					continue;//Not a "problem".
				}
				listProblemsFiltered.Add(listProblemsAll[i]);
			}
			_listProblemsFiltered=listProblemsFiltered;
			PrepareCodes(listProblemsFiltered);
		}

		///<summary>Does validation on the filtered list. NEEDS TO BE ENHANCED.
		///The listWarnings cannot be null. Adds warnings to listWarnings. Warnings can be duplicated.</summary>
		private static string ValidateProcedure(Patient pat,DateTime date,List<string> listWarnings) {
			FilterProcedure(pat,date);
			for(int i=0;i<_listProcsFiltered.Count;i++) {
				if(string.IsNullOrWhiteSpace(ProcedureCodes.GetProcCode(_listProcsFiltered[i].CodeNum).ProcCode)) {
					listWarnings.Add(Lans.g("EhrCCD","Procedure whose code is no longer in the list of procedure codes")+": "+_listProcsFiltered[i].ProcDate.ToShortDateString());
				}
			}
			return "";
		}

		///<summary>Filters list of procedures. Also runs validation.</summary>
		private static void FilterProcedure(Patient patCur,DateTime date) {
			List<Procedure> listProcsAll=Procedures.Refresh(patCur.PatNum);
			List<Procedure> listProcsFiltered=new List<Procedure>();
			for(int i=0;i<listProcsAll.Count;i++) {
				ProcedureCode procCode=ProcedureCodes.GetProcCode(listProcsAll[i].CodeNum);
				if(listProcsAll[i].ProcStatus==ProcStat.D) {
					continue;//Ignore deleted procedures.
				}
				if(listProcsAll[i].ProcStatus==ProcStat.TP) {
					continue;//Ignore treatment planned procedures.  These procedures should be sent out in the Care Plan section in the future.  We are not required to send treatment planned items.
				}
				if(listProcsAll[i].ProcStatus==ProcStat.R) {
					continue;//Ignore procedures referred out.  It is the responsibility of the treating dentist to record work they have performed.
				}
				if(date!=DateTime.MinValue && listProcsAll[i].ProcDate.Date!=date.Date) {
					continue;//Ignore procedures which are not on the given date if a date limitation was specified.
				}
				listProcsFiltered.Add(listProcsAll[i]);
			}
			_listProcsFiltered=listProcsFiltered;
			PrepareCodes(listProcsFiltered.ConvertAll(x => ("SNOMEDCT",x.SnomedBodySite)));
		}

		///<summary>Does validation on the filtered list. NEEDS TO BE ENHANCED.
		///The listWarnings cannot be null. Adds warnings to listWarnings. Warnings can be duplicated.</summary>
		private static string ValidateLabResults(Patient pat,List<string> listWarnings) {
			FilterLabResults(pat,listWarnings);
			//TODO: Add validation
			return "";
		}

		///<summary>All results but those of which nobody knows what was tested: these are named in listWarnings.</summary>
		private static void FilterLabResults(Patient patCur,List<string> listWarnings) {
			List<EhrLabResult> listLabResultAll=EhrLabResults.GetAllForPatient(patCur.PatNum);
			List<EhrLabResult> listLabResultFiltered=new List<EhrLabResult>();
			for(int i=0;i<listLabResultAll.Count;i++) {
				if(string.IsNullOrWhiteSpace(listLabResultAll[i].ObservationIdentifierID) && GetLabName(listLabResultAll[i])=="") {
					string value=GetLabValue(listLabResultAll[i],out string unit);
					listWarnings.Add(Lans.g("EhrCCD","Laboratory result left out, because it does not say what was tested")+": "+(listLabResultAll[i].ObservationDateTime+" "+value+" "+unit).Trim());
					continue;
				}
				listLabResultFiltered.Add(listLabResultAll[i]);
			}
			_listLabResultFiltered=listLabResultFiltered;
			PrepareCodes(listLabResultFiltered.ConvertAll(x => ("LOINC",x.ObservationIdentifierID)));
		}

		///<summary>Does validation on the filtered list. NEEDS TO BE ENHANCED.
		///The listWarnings cannot be null. Adds warnings to listWarnings. Warnings can be duplicated.</summary>
		private static string ValidateSocialHistory(Patient pat,List<string> listWarnings) {
			FilterSocialHistory(pat,listWarnings);
			//TODO: Add validation
			return "";
		}

		///<summary>The smoking assessments that have a result.  The others are named in listWarnings.</summary>
		private static void FilterSocialHistory(Patient patCur,List<string> listWarnings) {
			List<EhrMeasureEvent> listEhrMeasureEventsAll=EhrMeasureEvents.Refresh(patCur.PatNum);
			PrepareCodes(listEhrMeasureEventsAll.FindAll(x => x.EventType==EhrMeasureEventType.TobaccoUseAssessed).ConvertAll(x => (x.CodeSystemResult,x.CodeValueResult)));
			List<EhrMeasureEvent> listEhrMeasureEventsFiltered=new List<EhrMeasureEvent>();
			for(int i=0;i<listEhrMeasureEventsAll.Count;i++) {
				if(listEhrMeasureEventsAll[i].EventType!=EhrMeasureEventType.TobaccoUseAssessed) {
					continue;
				}
				if(string.IsNullOrWhiteSpace(listEhrMeasureEventsAll[i].CodeValueResult)) {
					listWarnings.Add(Lans.g("EhrCCD","Smoking assessment left out, because it has no result")+(listEhrMeasureEventsAll[i].DateTEvent.Year<1880 ? "" : ": "+listEhrMeasureEventsAll[i].DateTEvent.ToShortDateString()));
					continue;
				}
				if(listEhrMeasureEventsAll[i].DateTEvent.Year<1880) {
					listWarnings.Add(Lans.g("EhrCCD","Smoking assessment without a date")+": "+GetCodeName(listEhrMeasureEventsAll[i].CodeSystemResult,listEhrMeasureEventsAll[i].CodeValueResult));
				}
				WarnCodeWithoutName(listEhrMeasureEventsAll[i].CodeSystemResult,listEhrMeasureEventsAll[i].CodeValueResult,listWarnings);
				listEhrMeasureEventsFiltered.Add(listEhrMeasureEventsAll[i]);
			}
			_listEhrMeasureEventsFiltered=listEhrMeasureEventsFiltered;
		}

		///<summary>Does validation on the filtered list. NEEDS TO BE ENHANCED.</summary>
		private static string ValidateVitalsSign(Patient pat,DateTime date) {
			FilterVitalSign(pat,date);
			//TODO: Add validation
			return "";
		}

		///<summary>Filters list of procedures. Also runs validation.</summary>
		private static void FilterVitalSign(Patient patCur,DateTime date) {
			List<Vitalsign> listVitalSignsAll=Vitalsigns.Refresh(patCur.PatNum);
			List<Vitalsign> listVitalSignsFiltered=new List<Vitalsign>();
			for(int i=0;i<listVitalSignsAll.Count;i++) {
				Vitalsign vitalsign=listVitalSignsAll[i];
				//Each of the vital sign values are optional, so we must skip filter out empty vital signs.
				float bmi=Vitalsigns.CalcBMI(vitalsign.Weight,vitalsign.Height);//will be 0 if either wight is 0 or height is 0.
				if(vitalsign.Height==0 && vitalsign.Weight==0 && bmi==0 && (vitalsign.BpSystolic==0 || vitalsign.BpDiastolic==0)) {
					continue;//Nothing to report.
				}
				if(date!=DateTime.MinValue && vitalsign.DateTaken.Date!=date.Date) {
					continue;//Ignore vital signs which are not on the given date if a date limitation was specified.
				}
				listVitalSignsFiltered.Add(listVitalSignsAll[i]);
			}
			_listVitalSignsFiltered=listVitalSignsFiltered;
		}

		#endregion CCD Creation

		#region CCD Reading

		///<summary>Returns the PatNum for the unique patient who matches the patient name and birthdate within the CCD document xmlDocCcd.
		///Returns 0 if there are no patient matches, or several: a person attaches it.  A clone and its original are one patient.</summary>
		public static long GetCCDpat(XmlDocument xmlDocCcd) {
			XmlNodeList xmlNodeList=xmlDocCcd.GetElementsByTagName("patient");//According to the CCD documentation, there should be one patient node, or no patient node.
			if(xmlNodeList.Count==0) {
				return 0;//No patient node, therefore no patient to match.
			}
			XmlNode xmlNodePat=xmlNodeList[0];
			string fName="";
			string lName="";
			DateTime birthDate=DateTime.MinValue;
			for(int i=0;i<xmlNodePat.ChildNodes.Count;i++) {
				if(xmlNodePat.ChildNodes[i].Name.Trim().ToLower()=="name") {
					XmlNode xmlNodeName=xmlNodePat.ChildNodes[i];
					for(int j=0;j<xmlNodeName.ChildNodes.Count;j++) {
						if(xmlNodeName.ChildNodes[j].Name.Trim().ToLower()=="given") {
							if(fName=="") {//The first and middle names are both referred to as "given" name.  The first given name is the patient's first name.
								fName=xmlNodeName.ChildNodes[j].InnerText.Trim();
							}
						}
						else if(xmlNodeName.ChildNodes[j].Name.Trim().ToLower()=="family") {
							lName=xmlNodeName.ChildNodes[j].InnerText.Trim();
						}
					}
				}
				else if(xmlNodePat.ChildNodes[i].Name.Trim().ToLower()=="birthtime") {
					XmlNode xmlNodeBirthtime=xmlNodePat.ChildNodes[i];
					for(int j=0;j<xmlNodeBirthtime.Attributes.Count;j++) {
						if(xmlNodeBirthtime.Attributes[j].Name.Trim().ToLower()!="value") {
							continue;
						}
						string strBirthTimeVal=xmlNodeBirthtime.Attributes[j].Value;
						int birthYear=int.Parse(strBirthTimeVal.Substring(0,4));//Year will always be in the first 4 digits of the date, for all flavors of the HL7 TS type.
						int birthMonth=1;
						if(strBirthTimeVal.Length>=6) {
							birthMonth=int.Parse(strBirthTimeVal.Substring(4,2));//If specified, month will always be in the 5th-6th digits of the date, for all flavors of the HL7 TS type.
						}
						int birthDay=1;
						if(strBirthTimeVal.Length>=8) {
							birthDay=int.Parse(strBirthTimeVal.Substring(6,2));//If specified, day will always be in the 7th-8th digits of the date, for all flavors of the HL7 TS type.
						}
						birthDate=new DateTime(birthYear,birthMonth,birthDay);
					}
				}
			}
			//A match cannot be made unless the CCD message includes first and last name as well as a specified birthdate, 
			//because we do not want to automatically attach Direct messages to patients unless we are certain that the match makes sense.
			//The user can always manually attach the incoming Direct message to a patient if the automatic matching fails, so it is good that the automatic matching is strict.
			//Automatic matching is not required for EHR, but it is "highly recommended when possible" according to Drummond.
			if(lName=="" || fName=="" || birthDate.Year<1880) {
				return 0;
			}
			List<Patient> listPatients=HL7.HL7PatientFinder.GetPatsByNameAndBirthday(lName,fName,birthDate,out _);
			return listPatients.Count==1 ? listPatients[0].PatNum : 0;
		}

		///<summary>Recursive. Returns all nodes matching the specified tag name (case insensitive) which also have all of the specified attributes (case sensitive names).
		///Attributes must be listed in pairs by attribute name then attribute value.</summary>
		private static List<XmlNode> GetNodesByTagNameAndAttributes(XmlNode xmlNode,string strTagName,params string[] arrayAttributes) {
			//Test the current node for tag name and attributes.
			List<XmlNode> retVal=new List<XmlNode>();
			if(xmlNode.Name.Trim().ToLower()==strTagName.Trim().ToLower()) {//Tag name match.
				bool isAttributeMatch=true;
				for(int i=0;i<arrayAttributes.Length;i+=2) {
					string strAttributeName=arrayAttributes[i];
					string strAttributeValue=arrayAttributes[i+1];
					if(GetAttribute(xmlNode,strAttributeName).ToLower()!=strAttributeValue.Trim().ToLower()) {
						isAttributeMatch=false;
						break;
					}
				}
				if(isAttributeMatch) {
					retVal.Add(xmlNode);
				}
			}
			//Test child nodes.
			for(int i=0;i<xmlNode.ChildNodes.Count;i++) {
				retVal.AddRange(GetNodesByTagNameAndAttributes(xmlNode.ChildNodes[i],strTagName,arrayAttributes));
			}
			return retVal;
		}

		///<summary>Trimmed.  "" when the node does not have it.  At most as long as the columns it may go to.</summary>
		private static string GetAttribute(XmlNode xmlNode,string name) {
			string value=xmlNode.Attributes?[name]?.Value.Trim()??"";
			return value.Length>255 ? value.Substring(0,255) : value;
		}

		///<summary>The first child with this name.  Null when there is none.</summary>
		private static XmlNode GetChild(XmlNode xmlNode,string strTagName) {
			for(int i=0;i<xmlNode.ChildNodes.Count;i++) {
				if(xmlNode.ChildNodes[i].Name.Trim().ToLower()==strTagName.ToLower()) {
					return xmlNode.ChildNodes[i];
				}
			}
			return null;
		}

		///<summary>What a coded element has from this code system, by itself or as its translation from another one.  "" when it has none.</summary>
		private static string GetCode(XmlNode xmlNodeCode,string strCodeSystem) {
			if(GetAttribute(xmlNodeCode,"codeSystem")==strCodeSystem && GetAttribute(xmlNodeCode,"code")!="") {
				return GetAttribute(xmlNodeCode,"code");
			}
			for(int i=0;i<xmlNodeCode.ChildNodes.Count;i++) {
				if(xmlNodeCode.ChildNodes[i].Name.Trim().ToLower()=="translation" && GetAttribute(xmlNodeCode.ChildNodes[i],"codeSystem")==strCodeSystem) {
					return GetAttribute(xmlNodeCode.ChildNodes[i],"code");
				}
			}
			return "";
		}

		///<summary>The RxNorm code of a received record.  0 when it has none, or one that is no number.</summary>
		private static long GetRxCui(XmlNode xmlNodeCode) {
			if(!long.TryParse(GetCode(xmlNodeCode,strCodeSystemRxNorm),NumberStyles.None,CultureInfo.InvariantCulture,out long rxCui)) {
				return 0;
			}
			return rxCui;
		}

		///<summary>What a coded element is called: by its code's name, else by the words of the sender, else by the name beside it.  "" when nothing names it.</summary>
		private static string GetName(XmlNode xmlNodeCode) {
			string name=GetAttribute(xmlNodeCode,"displayName");
			if(name=="") {
				name=GetText(GetChild(xmlNodeCode,"originalText"));
			}
			for(int i=0;i<xmlNodeCode.ChildNodes.Count;i++) {
				if(name=="" && xmlNodeCode.ChildNodes[i].Name.Trim().ToLower()=="translation") {
					name=GetAttribute(xmlNodeCode.ChildNodes[i],"displayName");
				}
			}
			if(name=="" && xmlNodeCode.ParentNode!=null) {
				name=GetText(GetChild(xmlNodeCode.ParentNode,"name"));
			}
			return name;
		}

		///<summary>The text of an element on one line, or the text in the readable part of the document that it refers to.  "" for null.  At most as long as the columns it may go to.</summary>
		private static string GetText(XmlNode xmlNode) {
			if(xmlNode==null) {
				return "";
			}
			string text=xmlNode.InnerText;
			XmlNode xmlNodeReference=GetChild(xmlNode,"reference");
			if(string.IsNullOrWhiteSpace(text) && xmlNodeReference!=null && GetAttribute(xmlNodeReference,"value").StartsWith("#")) {
				text=GetNodeById(xmlNode.OwnerDocument.DocumentElement,GetAttribute(xmlNodeReference,"value").Substring(1))?.InnerText??"";
			}
			text=Regex.Replace(text,@"\s+"," ").Trim();
			return text.Length>255 ? text.Substring(0,255) : text;
		}

		private static XmlNode GetNodeById(XmlNode xmlNode,string id) {
			if(GetAttribute(xmlNode,"ID")==id) {
				return xmlNode;
			}
			for(int i=0;i<xmlNode.ChildNodes.Count;i++) {
				XmlNode xmlNodeFound=GetNodeById(xmlNode.ChildNodes[i],id);
				if(xmlNodeFound!=null) {
					return xmlNodeFound;
				}
			}
			return null;
		}

		///<summary>The entry says that the patient does not have or take this.</summary>
		private static bool IsNegated(XmlNode xmlNode) {
			return GetAttribute(xmlNode,"negationInd").ToLower()=="true";
		}

		///<summary>An entry without content that stands in a section because one is required: it, or its section, says that there is no information (nullFlavor NI), or the readable part of the section is one of
		///those that GenerateCCD() writes for an empty section, now or before.</summary>
		private static bool IsPlaceholder(XmlNode xmlNodeEntry) {
			XmlNode xmlNode=xmlNodeEntry;
			while(xmlNode!=null) {
				if(GetAttribute(xmlNode,"nullFlavor")=="NI") {
					return true;
				}
				if(xmlNode.Name.Trim().ToLower()=="section") {
					string text=GetText(GetChild(xmlNode,"text"));
					return text.ToLower()=="none" || text==GetTextEmpty(true) || text==GetTextEmpty(false);
				}
				xmlNode=xmlNode.ParentNode;
			}
			return false;
		}

		///<summary>The SNOMED CT code of the first status observation with this template in xmlNode.  "" when there is none, or none that is known.</summary>
		private static string GetStatusCode(XmlNode xmlNode,string strTemplate) {
			return GetNodesByTagNameAndAttributesFromList(GetParentNodes(GetNodesByTagNameAndAttributes(xmlNode,"templateId","root",strTemplate)),"value")
				.Select(x => GetCode(x,strCodeSystemSnomed)).FirstOrDefault(x => x!="")??"";
		}

		///<summary>Each parent once: a newer document has a template twice in the same element, with and without its version.</summary>
		private static List<XmlNode> GetParentNodes(List<XmlNode> listXmlNodes) {
			List<XmlNode> retVal=new List<XmlNode>();
			for(int i=0;i<listXmlNodes.Count;i++) {
				if(!retVal.Contains(listXmlNodes[i].ParentNode)) {
					retVal.Add(listXmlNodes[i].ParentNode);
				}
			}
			return retVal;
		}

		///<summary>Calls GetNodesByTagNameAndAttributes() for each item in listXmlNode.</summary>
		private static List<XmlNode> GetNodesByTagNameAndAttributesFromList(List<XmlNode> listXmlNode,string strTagName,params string[] arrayAttributes) {
			List<XmlNode> retVal=new List<XmlNode>();
			for(int i=0;i<listXmlNode.Count;i++) {
				retVal.AddRange(GetNodesByTagNameAndAttributes(listXmlNode[i],strTagName,arrayAttributes));
			}
			return retVal;
		}

		private static DateTime DateTimeFromString(string strDateTime) {
			if(strDateTime==null) {
				return DateTime.MinValue;
			}
			string strDateTimeFormat="";
			if(strDateTime.Length==19) {
				strDateTimeFormat="yyyyMMddHHmmsszzz";
			}
			else if(strDateTime.Length==17) {
				strDateTimeFormat="yyyyMMddHHmmzzz";
			}
			else if(strDateTime.Length==8) {
				strDateTimeFormat="yyyyMMdd";
			}
			else if(strDateTime.Length==6) {
				strDateTimeFormat="yyyyMM";
			}
			else if(strDateTime.Length==4) {
				strDateTimeFormat="yyyy";
			}
			try {
				return DateTime.ParseExact(strDateTime,strDateTimeFormat,CultureInfo.CurrentCulture.DateTimeFormat);
			}
			catch {
			}
			return DateTime.MinValue;
		}

		///<summary>Gets the start date (aka low node) from the effectiveTime node passed in.  Returns the date time value set in the low node if present.  If low node does not exist, it returns the value within the effectiveTime node.  Returns MinValue if low attribute is "nullflavor" or if parsing fails.</summary>
		private static DateTime GetEffectiveTimeLow(XmlNode xmlNodeEffectiveTime) {
			DateTime strEffectiveTimeValue=DateTime.MinValue;
			List<XmlNode> listLowVals=GetNodesByTagNameAndAttributes(xmlNodeEffectiveTime,"low");
			if(listLowVals.Count>0 && listLowVals[0].Attributes["nullFlavor"]!=null) {
				return strEffectiveTimeValue;
			}
			if(listLowVals.Count>0 && listLowVals[0].Attributes["value"]!=null) {
				strEffectiveTimeValue=DateTimeFromString(listLowVals[0].Attributes["value"].Value);
			}
			else if(xmlNodeEffectiveTime.Attributes["value"]!=null) {
				strEffectiveTimeValue=DateTimeFromString(xmlNodeEffectiveTime.Attributes["value"].Value);
			}
			return strEffectiveTimeValue;
		}

		private static DateTime GetEffectiveTimeHigh(XmlNode xmlNodeEffectiveTime) {
			DateTime strEffectiveTimeValue=DateTime.MinValue;
			List<XmlNode> listLowVals=GetNodesByTagNameAndAttributes(xmlNodeEffectiveTime,"high");
			if(listLowVals.Count>0 && listLowVals[0].Attributes["nullFlavor"]!=null) {
				return strEffectiveTimeValue;
			}
			if(listLowVals.Count>0 && listLowVals[0].Attributes["value"]!=null) {
				strEffectiveTimeValue=DateTimeFromString(listLowVals[0].Attributes["value"].Value);
			}
			else {
				//We do not take the string from the xmlNodeEffectiveTime value attribute, because we need to be careful importing high/stop dates.
				//The examples suggest that th xmlNodeEffectiveTime value attribute will contain the minimum datetime.
			}
			return strEffectiveTimeValue;
		}

		///<summary>Fills listMedicationPats and listMedications using the information found in the CCD document xmlDocCcd.  Does NOT insert any records into the db.  Returns how many entries of the document are in no list because they have neither a code nor a name: the user has to be told.
		///listMarkedCompleted: gets the rows of listMedicationPats whose entry is completed but has no end date.  Some programs mean the prescription by that, not the patient, so the row counts as taken and the user has to be told.</summary>
		public static int GetListMedicationPats(XmlDocument xmlDocCcd,List<MedicationPat> listMedicationPats,List<MedicationPat> listMarkedCompleted=null) {
			//The length of listMedicationPats and listMedications will be the same. The information in listMedications might have duplicates.
			//Neither list of objects will be inserted into the db, so there will be no primary or foreign keys.
			//List<XmlNode> listMedicationDispenseTemplates=GetNodesByTagNameAndAttributes(xmlDocCcd,"templateId","root","2.16.840.1.113883.10.20.22.4.18");//Medication Dispense template.
			List<XmlNode> listMedicationDispenseTemplates=GetNodesByTagNameAndAttributes(xmlDocCcd,"templateId","root","2.16.840.1.113883.10.20.22.4.16");//Medication Activity template.
			List<XmlNode> listSupply=GetParentNodes(listMedicationDispenseTemplates);//POCD_HD00040.xls line 485
			int countNotTaken=0;
			List<MedicationPat> listMedicationPatsCompleted=new List<MedicationPat>();
			for(int i=0;i<listSupply.Count;i++) {
				if(IsNegated(listSupply[i])) {
					continue;
				}
				//We have to start fairly high in the tree so that we can get the effective time if it is available.
				List<XmlNode> xmlNodeEffectiveTimes=GetNodesByTagNameAndAttributes(listSupply[i],"effectiveTime");//POCD_HD00040.xls line 492. Not required.
				DateTime dateTimeEffectiveLow=DateTime.MinValue;
				DateTime dateTimeEffectiveHigh=DateTime.MinValue;
				if(xmlNodeEffectiveTimes.Count>0) {
					XmlNode xmlNodeEffectiveTime=xmlNodeEffectiveTimes[0];
					dateTimeEffectiveLow=GetEffectiveTimeLow(xmlNodeEffectiveTime);
					dateTimeEffectiveHigh=GetEffectiveTimeHigh(xmlNodeEffectiveTime);
				}
				XmlNode xmlNodeStatus=GetChild(listSupply[i],"statusCode");//Of the entry itself. What it was dispensed by, further down, has a status too.
				bool isCompletedWithoutEnd=xmlNodeStatus!=null && GetAttribute(xmlNodeStatus,"code").ToLowerInvariant()=="completed" && dateTimeEffectiveHigh.Year<1880;
				List<XmlNode> listMedicationActivityTemplates=GetNodesByTagNameAndAttributes(listSupply[i],"templateId","root","2.16.840.1.113883.10.20.22.4.23");//Medication Activity template.
				List<XmlNode> listProducts=GetParentNodes(listMedicationActivityTemplates);//List of manufaturedProduct and/or manufacturedLabeledDrug. POCD_HD00040.xls line 472.
				if(listProducts.Count==0) {
					listProducts=GetNodesByTagNameAndAttributes(listSupply[i],"manufacturedProduct");
				}
				List<XmlNode> listCodes=GetNodesByTagNameAndAttributesFromList(listProducts,"code").FindAll(x => GetRxCui(x)>0);
				if(listCodes.Count==0) {//We have nowhere to put other codes (for example, SNOMED). The medication is then known by its name.
					listCodes=GetNodesByTagNameAndAttributesFromList(listProducts,"code").FindAll(x => GetName(x)!="").Take(1).ToList();
				}
				if(listCodes.Count==0 && !IsPlaceholder(listSupply[i])) {
					countNotTaken++;
				}
				for(int j=0;j<listCodes.Count;j++) {
					MedicationPat medicationPat=new MedicationPat();
					medicationPat.IsNew=true;//Needed for reconcile window to know this record is not in the db yet.
					medicationPat.RxCui=GetRxCui(listCodes[j]);
					medicationPat.MedDescript=GetMedicationName(listCodes[j]);
					medicationPat.DateStart=dateTimeEffectiveLow;
					medicationPat.DateStop=dateTimeEffectiveHigh;
					listMedicationPats.Add(medicationPat);
					if(isCompletedWithoutEnd) {
						listMedicationPatsCompleted.Add(medicationPat);
					}
				}
			}
			//Of a medication that is there twice the row that is taken stays, before that a row that is not marked as completed. One that was stopped does not hide that the patient takes it.
			int GetRank(MedicationPat medicationPat) {
				return !MedicationPats.IsMedActive(medicationPat) ? 2 : listMedicationPatsCompleted.Contains(medicationPat) ? 1 : 0;
			}
			List<MedicationPat> listMedicationPatsNoDupes=new List<MedicationPat>();
			for(int index=0;index<listMedicationPats.Count;index++) {
				MedicationPat medicationPatNew=listMedicationPats[index];
				int indexDupe=listMedicationPatsNoDupes.FindIndex(x => x.RxCui==medicationPatNew.RxCui
					&& (medicationPatNew.RxCui!=0 || string.Equals(x.MedDescript,medicationPatNew.MedDescript,StringComparison.OrdinalIgnoreCase)));//without a code, by name
				if(indexDupe==-1) {
					listMedicationPatsNoDupes.Add(medicationPatNew);
				}
				else if(GetRank(medicationPatNew)<GetRank(listMedicationPatsNoDupes[indexDupe])) {
					listMedicationPatsNoDupes[indexDupe]=medicationPatNew;
				}
			}
			listMedicationPats.Clear();
			for(int dupeIndex=0;dupeIndex<listMedicationPatsNoDupes.Count;dupeIndex++) {
				listMedicationPats.Add(listMedicationPatsNoDupes[dupeIndex]);
			}
			listMarkedCompleted?.AddRange(listMedicationPatsNoDupes.FindAll(x => listMedicationPatsCompleted.Contains(x)));
			return countNotTaken;
		}

		///<summary>Fills listDiseases and listDiseaseDef using the information found in the CCD document xmlDocCcd.  Does NOT insert any records into the db.  Returns how many entries of the document are in no list because they have neither a code nor a name: the user has to be told.</summary>
		public static int GetListDiseases(XmlDocument xmlDocCcd,List<Disease> listDiseases,List<DiseaseDef> listDiseaseDef) {
			//The length of listDiseases and listDiseaseDef will be the same. The information in listDiseaseDef might have duplicates.
			//Neither list of objects will be inserted into the db, so there will be no primary or foreign keys.
			List<XmlNode> listProblemActTemplate=GetNodesByTagNameAndAttributes(xmlDocCcd,"templateId","root","2.16.840.1.113883.10.20.22.4.3");// problem act template.
			List<XmlNode> listProbs=GetParentNodes(listProblemActTemplate);
			int countNotTaken=0;
			for(int i=0;i<listProbs.Count;i++) {
				//We have to start fairly high in the tree so that we can get the effective time if it is available.
				List<XmlNode> xmlNodeEffectiveTimes=GetNodesByTagNameAndAttributes(listProbs[i],"effectiveTime");
				DateTime dateTimeEffectiveLow=DateTime.MinValue;
				DateTime dateTimeEffectiveHigh=DateTime.MinValue;
				if(xmlNodeEffectiveTimes.Count>0) {
					XmlNode xmlNodeEffectiveTime=xmlNodeEffectiveTimes[0];
					dateTimeEffectiveLow=GetEffectiveTimeLow(xmlNodeEffectiveTime);
					dateTimeEffectiveHigh=GetEffectiveTimeHigh(xmlNodeEffectiveTime);
				}
				List<XmlNode> listProblemObservTemplate=GetNodesByTagNameAndAttributes(listProbs[i],"templateId","root","2.16.840.1.113883.10.20.22.4.4");// problem act template.
				List<XmlNode> listProbObs=GetParentNodes(listProblemObservTemplate);
				if(listProbObs.Count==0 && !IsNegated(listProbs[i]) && !IsPlaceholder(listProbs[i])) {
					countNotTaken++;
				}
				for(int j=0;j<listProbObs.Count;j++) {
					if(IsNegated(listProbObs[j])) {
						continue;
					}
					XmlNode xmlNodeValue=GetChild(listProbObs[j],"value");//Of the observation itself. Its status, further down, has a value too.
					string probCode="";//Another code than SNOMED has no place here. The problem is then known by its name.
					string probName="";
					if(xmlNodeValue!=null) {
						probCode=GetCode(xmlNodeValue,strCodeSystemSnomed);
						probName=GetName(xmlNodeValue);
					}
					if(probName=="" && probCode!="") {
						probName=Snomeds.GetByCode(probCode)?.Description??"";
						if(probName=="") {
							probName=strCodeSystemNameSnomed+" "+probCode;
						}
					}
					if(probName=="") {
						if(!IsPlaceholder(listProbs[i])) {
							countNotTaken++;
						}
						continue;
					}
					XmlNode xmlNodeType=GetChild(listProbObs[j],"code");
					string probStatus=GetStatusCode(listProbObs.Count==1 ? listProbs[i] : listProbObs[j],"2.16.840.1.113883.10.20.22.4.6");// Status Observation template.
					Disease dis=new Disease();
					dis.SnomedProblemType=xmlNodeType==null ? "" : GetCode(xmlNodeType,strCodeSystemSnomed);
					dis.DateStart=dateTimeEffectiveLow;
					dis.IsNew=true;
					bool hasEnded=dateTimeEffectiveHigh.Year>1880 && dateTimeEffectiveHigh.Date<=DateTime.Today;
					if(probStatus=="55561003" || (probStatus=="" && !hasEnded)) {//Active (qualifier value), or no status that is known, as in newer documents.
						dis.ProbStatus=ProblemStatus.Active;
					}
					else if(probStatus=="413322009") {//Problem resolved (finding)
						dis.ProbStatus=ProblemStatus.Resolved;
						dis.DateStop=dateTimeEffectiveHigh;
					}
					else {
						dis.ProbStatus=ProblemStatus.Inactive;
						dis.DateStop=dateTimeEffectiveHigh;
					}
					listDiseases.Add(dis);
					DiseaseDef disD=new DiseaseDef();
					disD.IsHidden=false;
					disD.IsNew=true;
					disD.SnomedCode=probCode;
					disD.DiseaseName=probName;
					listDiseaseDef.Add(disD);
				}
			}
			return countNotTaken;
		}

		///<summary>Fills listAllergies and listAllergyDefs using the information found in the CCD document xmlDocCcd.  A medication that the practice's list does not have goes into listMedicationsNew, and nothing is stored: AddMedications does that with the save.  Returns how many entries of the document are in no list because they have neither a code nor a name: the user has to be told.</summary>
		public static int GetListAllergies(XmlDocument xmlDocCcd,List<Allergy> listAllergies,List<AllergyDef> listAllergyDefs,List<Medication> listMedicationsNew) {
			//The length of listAllergies and listAllergyDefs will be the same: each allergy has the definition at its own place. The information in listAllergyDefs might have duplicates.
			//Neither list of objects will be inserted into the db, so there will be no primary or foreign keys.
			List<XmlNode> listAllergyProblemActTemplate=GetNodesByTagNameAndAttributes(xmlDocCcd,"templateId","root","2.16.840.1.113883.10.20.22.4.30");//Allergy problem act template.
			List<XmlNode> listActs=GetParentNodes(listAllergyProblemActTemplate);
			int countNotTaken=0;
			for(int i=0;i<listActs.Count;i++) {
				List<XmlNode> listAllergyObservationTemplates=GetNodesByTagNameAndAttributes(listActs[i],"templateId","root","2.16.840.1.113883.10.20.22.4.7");//Allergy observation template.
				List<XmlNode> listAllergy=GetParentNodes(listAllergyObservationTemplates);//List of Allergy Observations.
				if(listAllergy.Count==0 && !IsNegated(listActs[i]) && !IsPlaceholder(listActs[i])) {
					countNotTaken++;
				}
				for(int j=0;j<listAllergy.Count;j++) {
					if(IsNegated(listAllergy[j])) {
						continue;
					}
					XmlNode xmlNodeScope=listAllergy.Count==1 ? listActs[i] : listAllergy[j];
					//Only a status that is known to be another one makes the allergy inactive. Without one, or with an unknown one, it is active.
					string strStatus=GetStatusCode(xmlNodeScope,"2.16.840.1.113883.10.20.22.4.28");//Allergy status observation template.
					bool isActive=(strStatus=="" || strStatus=="55561003");//Active (qualifier value)
					//One allergy for each reaction, and one for an allergy without any. The severity, further down, has a value too.
					List<XmlNode> listReactions=GetParentNodes(GetNodesByTagNameAndAttributes(xmlNodeScope,"templateId","root","2.16.840.1.113883.10.20.22.4.9"))//Reaction observation template.
						.Select(x => GetChild(x,"value")).Where(x => x!=null && (GetName(x)!="" || GetCode(x,strCodeSystemSnomed)!="")).ToList();
					AllergyDef allergyDef=GetAllergyDef(listAllergy[j],listMedicationsNew);
					XmlNode xmlNodeOnset=GetChild(listAllergy[j],"effectiveTime");//Of the observation itself: when the allergy began. That of the act, further up, is when it was written down.
					DateTime dateAdverseReaction=xmlNodeOnset==null ? DateTime.MinValue : GetEffectiveTimeLow(xmlNodeOnset);
					if(allergyDef.Description=="") {
						if(listReactions.Count==0 && IsPlaceholder(listActs[i])) {
							continue;//Also when the entry has a type, as the empty one of GenerateCCD() does.
						}
						XmlNode xmlNodeType=GetChild(listAllergy[j],"value");
						allergyDef.Description=xmlNodeType==null ? "" : GetName(xmlNodeType);//"Drug allergy": what is known of it
						if(allergyDef.Description=="") {
							allergyDef.Description=Lans.g("EhrCCD","Allergy without a name");//The staff see that there is one. The API does not take one without a name.
						}
					}
					for(int k=0;k<Math.Max(listReactions.Count,1);k++) {
						Allergy allergy=new Allergy();
						allergy.IsNew=true;//Needed for reconcile window to know this record is not in the db yet.
						allergy.SnomedReaction="";
						allergy.Reaction="";
						if(k<listReactions.Count) {
							allergy.Reaction=GetName(listReactions[k]);
							allergy.SnomedReaction=GetCode(listReactions[k],strCodeSystemSnomed);//We can only import Snomeds
						}
						allergy.DateAdverseReaction=dateAdverseReaction;
						allergy.StatusIsActive=isActive;
						listAllergies.Add(allergy);
						listAllergyDefs.Add(allergyDef);
					}
				}
			}
			return countNotTaken;
		}

		///<summary>What an allergy observation says the patient does not tolerate.  Its medication goes into listMedicationsNew when the practice's list does not have it, and the definition then has a number below zero for it.  Something else (a food, or what has neither a code nor a
		///name) has no medication.  The description is empty when nothing says what it is.  The UNII is there when it has the form of one, also beside a medication: the allergy is looked up by it.</summary>
		private static AllergyDef GetAllergyDef(XmlNode xmlNodeObservation,List<Medication> listMedicationsNew) {
			AllergyDef allergyDef=new AllergyDef();
			allergyDef.IsNew=true;//Needed for reconcile window to know this record is not in the db yet.
			allergyDef.IsHidden=false;
			allergyDef.UniiCode="";
			allergyDef.SnomedType=SnomedAllergy.None;
			allergyDef.Description="";
			XmlNode xmlNodeType=GetChild(xmlNodeObservation,"value");//Of the observation itself. Its status and its reactions, further down, have a value too.
			if(xmlNodeType!=null) {
				allergyDef.SnomedType=GetSnomedType(GetCode(xmlNodeType,strCodeSystemSnomed));//We can only import Snomeds
			}
			List<XmlNode> listSubstances=new List<XmlNode>();//Of the observation itself. A medication that a reaction was treated with, further down, has a code too.
			for(int i=0;i<xmlNodeObservation.ChildNodes.Count;i++) {
				if(xmlNodeObservation.ChildNodes[i].Name.Trim().ToLower()=="participant") {
					listSubstances.AddRange(GetNodesByTagNameAndAttributes(xmlNodeObservation.ChildNodes[i],"playingEntity"));
				}
			}
			List<XmlNode> listCodes=GetNodesByTagNameAndAttributesFromList(listSubstances,"code");
			XmlNode xmlNodeCode=listCodes.Find(x => GetRxCui(x)>0)??listCodes.Find(x => GetAttribute(x,"codeSystem")==strCodeSystemRxNorm);
			XmlNode xmlNodeUnii=xmlNodeCode??listCodes.Find(x => GetName(x)!="")??listCodes.FirstOrDefault();//The code that also names the allergy.
			string uniiCode=xmlNodeUnii==null ? "" : GetCode(xmlNodeUnii,strCodeSystemUnii);
			if(AllergyDefs.IsUnii(uniiCode)) {
				allergyDef.UniiCode=uniiCode.ToUpperInvariant();//As it is entered: the window of a definition takes capitals only.
			}
			if(xmlNodeCode==null) {//Not a medication.
				allergyDef.Description=listCodes.Select(GetName).Concat(listSubstances.Select(x => GetText(GetChild(x,"name")))).FirstOrDefault(x => x!="")??"";
				if(allergyDef.Description=="" && allergyDef.UniiCode!="") {//Never "Allergy without a name": the next one without a name would be found by that, and get this substance.
					allergyDef.Description=strCodeSystemNameUnii+" "+allergyDef.UniiCode;
				}
			}
			else {
				allergyDef.Description=GetMedicationName(xmlNodeCode);//Not required in a CCD.
				allergyDef.MedicationNum=GetMedicationNum(GetRxCui(xmlNodeCode),allergyDef.Description.Trim(),listMedicationsNew);
				XmlNode xmlNodeOriginalText=GetChild(xmlNodeCode,"originalText");
				if(xmlNodeOriginalText!=null && GetChild(xmlNodeOriginalText,"reference")==null && GetText(xmlNodeOriginalText)!="") {
					allergyDef.Description=GetText(xmlNodeOriginalText);//As the sender calls the allergy. The medication keeps its own name.
				}
			}
			return allergyDef;
		}

		///<summary>The number in the practice's list. A medication that is not there yet: below zero, its place in listMedicationsNew, the same for each allergy to it. 0 without a name.</summary>
		private static long GetMedicationNum(long rxCui,string name,List<Medication> listMedicationsNew) {
			Medication medication=Medications.FindForRecord(rxCui,name);
			if(medication!=null) {
				return medication.MedicationNum;
			}
			if(name=="") {
				return 0;
			}
			int idx=listMedicationsNew.FindIndex(x => rxCui>0 ? x.RxCui==rxCui : x.RxCui==0 && string.Equals(x.MedName,name,StringComparison.OrdinalIgnoreCase));
			if(idx==-1) {
				listMedicationsNew.Add(new Medication { MedName=name,RxCui=Math.Max(rxCui,0) });
				idx=listMedicationsNew.Count-1;
			}
			return -(idx+1);
		}

		///<summary>With the save of the allergies: stores the medications that these definitions need and the practice's list does not have, and gives the definitions their numbers. None for a user who may not
		///change allergies, because the save is refused then. A medication that the user may not add leaves the definition its name alone.</summary>
		public static void AddMedications(List<AllergyDef> listAllergyDefs,List<Medication> listMedicationsNew) {
			bool isAllowed=Security.IsAuthorized(EnumPermType.PatAllergyListEdit,true);
			foreach(AllergyDef allergyDef in listAllergyDefs.Where(x => x.MedicationNum<0)) {
				Medication medication=listMedicationsNew[(int)-allergyDef.MedicationNum-1];
				allergyDef.MedicationNum=isAllowed ? Medications.FindOrMakeForRecord(medication.RxCui,medication.MedName)?.MedicationNum??0 : 0;
			}
		}

		///<summary>As GetName, else by the practice's RxNorm table, else by the code itself.  "" without a code too.</summary>
		private static string GetMedicationName(XmlNode xmlNodeCode) {
			string name=GetName(xmlNodeCode);
			long rxCui=GetRxCui(xmlNodeCode);
			if(name=="" && rxCui>0) {
				name=(RxNorms.GetDescByRxCui(rxCui.ToString())??"").Trim();
				if(name=="") {
					name=strCodeSystemNameRxNorm+" "+rxCui;
				}
			}
			return name;
		}

		private static SnomedAllergy GetSnomedType(string strCode) {
			switch(strCode) {
				case "419511003":
					return SnomedAllergy.AdverseReactionsToDrug;
				case "418471000":
					return SnomedAllergy.AdverseReactionsToFood;
				case "418038007":
					return SnomedAllergy.AdverseReactionsToSubstance;
				case "419199007":
					return SnomedAllergy.AllergyToSubstance;
				case "416098002":
					return SnomedAllergy.DrugAllergy;
				case "59037007":
					return SnomedAllergy.DrugIntolerance;
				case "414285001":
					return SnomedAllergy.FoodAllergy;
				case "235719002":
					return SnomedAllergy.FoodIntolerance;
				case "420134006":
					return SnomedAllergy.AdverseReactions;
				default:
					return SnomedAllergy.None;
			}
		}

		#endregion CCD Reading

		#region Helpers

		public static bool IsCCD(string strXml) {
			XmlDocument doc=new XmlDocument();
			try {
				doc.LoadXml(strXml);
			}
			catch {
				return false;
			}
			if(doc.DocumentElement.Name.ToLower()=="clinicaldocument") {//CCD and CCDA
				return true;
			}
			else if(doc.DocumentElement.Name.ToLower()=="continuityofcarerecord" || doc.DocumentElement.Name.ToLower()=="ccr:continuityofcarerecord") {//CCR
				return true;
			}
			return false;
		}

		public static bool IsCcdEmailAttachment(EmailAttach emailAttach) {
			if(Path.GetExtension(emailAttach.ActualFileName??"").ToLower()!=".xml") {//before the file is asked for
				return false;
			}
			string strFilePathAttach=StoredFiles.TryGetAttachPath(emailAttach);
			if(strFilePathAttach==null) {
				return false;
			}
			string strTextXml=FileAtoZ.ReadAllText(strFilePathAttach);
			if(!EhrCCD.IsCCD(strTextXml)) {
				return false;
			}
			return true;
		}

		public static bool HasCcdEmailAttachment(EmailMessage emailMessage) {
			if(emailMessage.Attachments==null) {
				return false;
			}
			for(int i=0;i<emailMessage.Attachments.Count;i++) {
				if(EhrCCD.IsCcdEmailAttachment(emailMessage.Attachments[i])) {
					return true;
				}
			}
			return false;
		}


		#endregion Helpers

	}
}
