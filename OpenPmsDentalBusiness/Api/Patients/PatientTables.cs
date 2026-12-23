// MA-ROUTE-PAT (docs/specs/api-patients.md, section 6): the tables of patients and families as the specification has them, for Api.Rows (the one adapter) and
// for the saves of this folder that send only the columns that changed. Written here as tools/api-client/generate_api_client.py gives them from the pinned
// specification: to be moved to its rows.txt, where the other tables are.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using OpenPmsDentalBusiness.Api.Rows;

namespace OpenPmsDentalBusiness.Api.PatientsArea {
	public static class PatientTables {
		#region Enums: each member's name and the number the program stores
		private static readonly ApiRowEnum _enumContactMethod=new ApiRowEnum("ContactMethod",("None",0),("DoNotCall",1),("HmPhone",2),("WkPhone",3),("WirelessPh",4),("Email",5),("SeeNotes",6),("Mail",7),("TextMessage",8));
		private static readonly ApiRowEnum _enumEnumPopupLevel=new ApiRowEnum("EnumPopupLevel",("Patient",0),("Family",1),("SuperFamily",2),("Automation",3));
		private static readonly ApiRowEnum _enumGuardianRelationship=new ApiRowEnum("GuardianRelationship",("None",0),("Mother",1),("Stepfather",2),("Stepmother",3),("Grandfather",4),("Grandmother",5),("Father",6),("Brother",7),("CareGiver",8),("FosterChild",9),("Guardian",10),("Grandparent",11),("Other",12),("Parent",13),("Stepchild",14),("Self",15),("Sibling",16),("Sister",17),("Spouse",18),("Child",19),("LifePartner",20),("Friend",21),("Grandchild",22),("Sitter",23));
		private static readonly ApiRowEnum _enumPatConsentFlags=new ApiRowEnum("PatConsentFlags",("None",0),("ShareMedicationHistoryErx",1));
		private static readonly ApiRowEnum _enumPatRestrict=new ApiRowEnum("PatRestrict",("None",0),("ApptSchedule",1));
		private static readonly ApiRowEnum _enumPatientGender=new ApiRowEnum("PatientGender",("Male",0),("Female",1),("Unknown",2),("Other",3));
		private static readonly ApiRowEnum _enumPatientGrade=new ApiRowEnum("PatientGrade",("Unknown",0),("First",1),("Second",2),("Third",3),("Fourth",4),("Fifth",5),("Sixth",6),("Seventh",7),("Eighth",8),("Ninth",9),("Tenth",10),("Eleventh",11),("Twelfth",12),("PrenatalWIC",13),("PreK",14),("Kindergarten",15),("Other",16));
		private static readonly ApiRowEnum _enumPatientPosition=new ApiRowEnum("PatientPosition",("Single",0),("Married",1),("Child",2),("Widowed",3),("Divorced",4));
		private static readonly ApiRowEnum _enumPatientStatus=new ApiRowEnum("PatientStatus",("Patient",0),("NonPatient",1),("Inactive",2),("Archived",3),("Deleted",4),("Deceased",5),("Prospective",6));
		private static readonly ApiRowEnum _enumPronounPreferred=new ApiRowEnum("PronounPreferred",("None",0),("HeHim",1),("SheHer",2),("TheyThem",3));
		private static readonly ApiRowEnum _enumReferralToStatus=new ApiRowEnum("ReferralToStatus",("None",0),("Declined",1),("Scheduled",2),("Consulted",3),("InTreatment",4),("Complete",5));
		private static readonly ApiRowEnum _enumReferralType=new ApiRowEnum("ReferralType",("RefTo",0),("RefFrom",1),("RefCustom",2));
		private static readonly ApiRowEnum _enumTreatmentUrgency=new ApiRowEnum("TreatmentUrgency",("Unknown",0),("NoProblems",1),("NeedsCare",2),("Urgent",3));
		private static readonly ApiRowEnum _enumYN=new ApiRowEnum("YN",("Unknown",0),("Yes",1),("No",2));
		#endregion Enums

		///<summary>A patient field's value.</summary>
		public static ApiRowTable PatField { get; }=new ApiRowTable(typeof(OpenPmsDentalBusiness.PatField),"patfield","/patfields","PatFieldNum",new[] {
			new ApiRowColumn("PatFieldNum",ApiRowKind.Key,ApiRowUse.None),
			new ApiRowColumn("PatNum",ApiRowKind.Key,ApiRowUse.Create,isNullable:true),
			new ApiRowColumn("FieldName",ApiRowKind.Text,ApiRowUse.Create),
			new ApiRowColumn("FieldValue",ApiRowKind.Text,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("SecUserNumEntry",ApiRowKind.Key,ApiRowUse.None,isNullable:true),
			new ApiRowColumn("SecDateEntry",ApiRowKind.Date,ApiRowUse.None,isNullable:true),
			new ApiRowColumn("SecDateTEdit",ApiRowKind.DateTime,ApiRowUse.None,isNullable:true),
		},
			get:new ApiOperation("getPatField","GET","/patfields/{PatFieldNum}","1.0",needsToken:true,takesIdempotencyKey:false,requiresIfMatch:false,
				permission:"FamilyModule,AppointmentsModule,ChartModule",typeRequest:null,typeResponse:typeof(JsonObject)),
			create:new ApiOperation("createPatField","POST","/patfields","1.0",needsToken:true,takesIdempotencyKey:true,requiresIfMatch:false,
				permission:"",typeRequest:typeof(JsonObject),typeResponse:typeof(JsonObject)),
			update:new ApiOperation("updatePatField","PUT","/patfields/{PatFieldNum}","1.0",needsToken:true,takesIdempotencyKey:false,requiresIfMatch:true,
				permission:"",typeRequest:typeof(JsonObject),typeResponse:typeof(JsonObject)),
			delete:new ApiOperation("deletePatField","DELETE","/patfields/{PatFieldNum}","1.0",needsToken:true,takesIdempotencyKey:false,requiresIfMatch:true,
				permission:"",typeRequest:null,typeResponse:null));

		///<summary>A restriction (appointment scheduling).</summary>
		public static ApiRowTable PatRestriction { get; }=new ApiRowTable(typeof(OpenPmsDentalBusiness.PatRestriction),"patrestriction","/patrestrictions","PatRestrictionNum",new[] {
			new ApiRowColumn("PatRestrictionNum",ApiRowKind.Key,ApiRowUse.None),
			new ApiRowColumn("PatNum",ApiRowKind.Key,ApiRowUse.Create,isNullable:true),
			new ApiRowColumn("PatRestrictType",ApiRowKind.Enum,ApiRowUse.Create,apiRowEnum:_enumPatRestrict),
		},
			get:new ApiOperation("getPatRestriction","GET","/patrestrictions/{PatRestrictionNum}","1.0",needsToken:true,takesIdempotencyKey:false,requiresIfMatch:false,
				permission:"FamilyModule,AppointmentsModule",typeRequest:null,typeResponse:typeof(JsonObject)),
			create:new ApiOperation("createPatRestriction","POST","/patrestrictions","1.0",needsToken:true,takesIdempotencyKey:true,requiresIfMatch:false,
				permission:"PatientApptRestrict",typeRequest:typeof(JsonObject),typeResponse:typeof(JsonObject)),
			delete:new ApiOperation("deletePatRestriction","DELETE","/patrestrictions/{PatRestrictionNum}","1.0",needsToken:true,takesIdempotencyKey:false,requiresIfMatch:true,
				permission:"PatientApptRestrict",typeRequest:null,typeResponse:null));

		///<summary>The EHR details, by the patient's number.</summary>
		public static ApiRowTable EhrPatient { get; }=new ApiRowTable(typeof(OpenPmsDentalBusiness.EhrPatient),"ehrpatient","/ehrpatients","PatNum",new[] {
			new ApiRowColumn("PatNum",ApiRowKind.Key,ApiRowUse.None,isNullable:true),
			new ApiRowColumn("MotherMaidenFname",ApiRowKind.Text,ApiRowUse.Update),
			new ApiRowColumn("MotherMaidenLname",ApiRowKind.Text,ApiRowUse.Update),
			new ApiRowColumn("VacShareOk",ApiRowKind.Enum,ApiRowUse.Update,apiRowEnum:_enumYN),
			new ApiRowColumn("MedicaidState",ApiRowKind.Text,ApiRowUse.Update),
			new ApiRowColumn("SexualOrientation",ApiRowKind.Text,ApiRowUse.Update),
			new ApiRowColumn("GenderIdentity",ApiRowKind.Text,ApiRowUse.Update),
			new ApiRowColumn("SexualOrientationNote",ApiRowKind.Text,ApiRowUse.Update),
			new ApiRowColumn("GenderIdentityNote",ApiRowKind.Text,ApiRowUse.Update),
			new ApiRowColumn("DischargeDate",ApiRowKind.DateTime,ApiRowUse.Update,isNullable:true),
		},
			get:new ApiOperation("getEhrPatient","GET","/ehrpatients/{PatNum}","1.0",needsToken:true,takesIdempotencyKey:false,requiresIfMatch:false,
				permission:"FamilyModule,ChartModule",typeRequest:null,typeResponse:typeof(JsonObject)),
			update:new ApiOperation("updateEhrPatient","PUT","/ehrpatients/{PatNum}","1.0",needsToken:true,takesIdempotencyKey:false,requiresIfMatch:true,
				permission:"PatientEdit,ChartModule",typeRequest:typeof(JsonObject),typeResponse:typeof(JsonObject)));

		///<summary>An employer.</summary>
		public static ApiRowTable Employer { get; }=new ApiRowTable(typeof(OpenPmsDentalBusiness.Employer),"employer","/employers","EmployerNum",new[] {
			new ApiRowColumn("EmployerNum",ApiRowKind.Key,ApiRowUse.None),
			new ApiRowColumn("EmpName",ApiRowKind.Text,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("Address",ApiRowKind.Text,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("Address2",ApiRowKind.Text,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("City",ApiRowKind.Text,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("State",ApiRowKind.Text,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("Zip",ApiRowKind.Text,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("Phone",ApiRowKind.Text,ApiRowUse.Create|ApiRowUse.Update),
		},
			get:new ApiOperation("getEmployer","GET","/employers/{EmployerNum}","1.0",needsToken:true,takesIdempotencyKey:false,requiresIfMatch:false,
				permission:"",typeRequest:null,typeResponse:typeof(JsonObject)),
			create:new ApiOperation("createEmployer","POST","/employers","1.0",needsToken:true,takesIdempotencyKey:true,requiresIfMatch:false,
				permission:"",typeRequest:typeof(JsonObject),typeResponse:typeof(JsonObject)),
			update:new ApiOperation("updateEmployer","PUT","/employers/{EmployerNum}","1.0",needsToken:true,takesIdempotencyKey:false,requiresIfMatch:true,
				permission:"",typeRequest:typeof(JsonObject),typeResponse:typeof(JsonObject)),
			delete:new ApiOperation("deleteEmployer","DELETE","/employers/{EmployerNum}","1.0",needsToken:true,takesIdempotencyKey:false,requiresIfMatch:true,
				permission:"",typeRequest:null,typeResponse:null));

		///<summary>A payor type.</summary>
		public static ApiRowTable PayorType { get; }=new ApiRowTable(typeof(OpenPmsDentalBusiness.PayorType),"payortype","/payortypes","PayorTypeNum",new[] {
			new ApiRowColumn("PayorTypeNum",ApiRowKind.Key,ApiRowUse.None),
			new ApiRowColumn("PatNum",ApiRowKind.Key,ApiRowUse.Create,isNullable:true),
			new ApiRowColumn("DateStart",ApiRowKind.Date,ApiRowUse.Create|ApiRowUse.Update,isNullable:true),
			new ApiRowColumn("SopCode",ApiRowKind.Text,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("Note",ApiRowKind.Text,ApiRowUse.Create|ApiRowUse.Update),
		},
			get:new ApiOperation("getPayorType","GET","/payortypes/{PayorTypeNum}","1.0",needsToken:true,takesIdempotencyKey:false,requiresIfMatch:false,
				permission:"FamilyModule,ChartModule",typeRequest:null,typeResponse:typeof(JsonObject)),
			create:new ApiOperation("createPayorType","POST","/payortypes","1.0",needsToken:true,takesIdempotencyKey:true,requiresIfMatch:false,
				permission:"FamilyModule,ChartModule",typeRequest:typeof(JsonObject),typeResponse:typeof(JsonObject)),
			update:new ApiOperation("updatePayorType","PUT","/payortypes/{PayorTypeNum}","1.0",needsToken:true,takesIdempotencyKey:false,requiresIfMatch:true,
				permission:"FamilyModule,ChartModule",typeRequest:typeof(JsonObject),typeResponse:typeof(JsonObject)),
			delete:new ApiOperation("deletePayorType","DELETE","/payortypes/{PayorTypeNum}","1.0",needsToken:true,takesIdempotencyKey:false,requiresIfMatch:true,
				permission:"FamilyModule,ChartModule",typeRequest:null,typeResponse:null));

		///<summary>An answer of an old questionnaire.</summary>
		public static ApiRowTable Question { get; }=new ApiRowTable(typeof(OpenPmsDentalBusiness.Question),"question","/questions","QuestionNum",new[] {
			new ApiRowColumn("QuestionNum",ApiRowKind.Key,ApiRowUse.None),
			new ApiRowColumn("PatNum",ApiRowKind.Key,ApiRowUse.None,isNullable:true),
			new ApiRowColumn("ItemOrder",ApiRowKind.Whole,ApiRowUse.None),
			new ApiRowColumn("Description",ApiRowKind.Text,ApiRowUse.None),
			new ApiRowColumn("Answer",ApiRowKind.Text,ApiRowUse.Update),
			new ApiRowColumn("FormPatNum",ApiRowKind.Key,ApiRowUse.None,isNullable:true),
		},
			get:new ApiOperation("getQuestion","GET","/questions/{QuestionNum}","1.0",needsToken:true,takesIdempotencyKey:false,requiresIfMatch:false,
				permission:"ChartModule,FamilyModule,AccountModule",typeRequest:null,typeResponse:typeof(JsonObject)),
			update:new ApiOperation("updateQuestion","PUT","/questions/{QuestionNum}","1.0",needsToken:true,takesIdempotencyKey:false,requiresIfMatch:true,
				permission:"ChartModule,AccountModule",typeRequest:typeof(JsonObject),typeResponse:typeof(JsonObject)));

		///<summary>An old questionnaire: only its delete.</summary>
		public static ApiRowTable FormPat { get; }=new ApiRowTable(typeof(OpenPmsDentalBusiness.FormPat),"formpat","/formpats","FormPatNum",new[] {
			new ApiRowColumn("FormPatNum",ApiRowKind.Key,ApiRowUse.None),
			new ApiRowColumn("PatNum",ApiRowKind.Key,ApiRowUse.None,isNullable:true),
			new ApiRowColumn("FormDateTime",ApiRowKind.DateTime,ApiRowUse.None,isNullable:true),
		},
			get:new ApiOperation("getFormPat","GET","/formpats/{FormPatNum}","1.0",needsToken:true,takesIdempotencyKey:false,requiresIfMatch:false,
				permission:"ChartModule,AccountModule",typeRequest:null,typeResponse:typeof(JsonObject)),
			delete:new ApiOperation("deleteFormPat","DELETE","/formpats/{FormPatNum}","1.0",needsToken:true,takesIdempotencyKey:false,requiresIfMatch:true,
				permission:"ChartModule,AccountModule",typeRequest:null,typeResponse:null));

		///<summary>A patient's reactivation.</summary>
		public static ApiRowTable Reactivation { get; }=new ApiRowTable(typeof(OpenPmsDentalBusiness.Reactivation),"reactivation","/reactivations","ReactivationNum",new[] {
			new ApiRowColumn("ReactivationNum",ApiRowKind.Key,ApiRowUse.None),
			new ApiRowColumn("PatNum",ApiRowKind.Key,ApiRowUse.Create,isNullable:true),
			new ApiRowColumn("ReactivationStatus",ApiRowKind.Key,ApiRowUse.Create|ApiRowUse.Update,isNullable:true),
			new ApiRowColumn("ReactivationNote",ApiRowKind.Text,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("DoNotContact",ApiRowKind.YesNo,ApiRowUse.Create|ApiRowUse.Update),
		},
			get:new ApiOperation("getReactivation","GET","/reactivations/{ReactivationNum}","1.0",needsToken:true,takesIdempotencyKey:false,requiresIfMatch:false,
				permission:"",typeRequest:null,typeResponse:typeof(JsonObject)),
			create:new ApiOperation("createReactivation","POST","/reactivations","1.0",needsToken:true,takesIdempotencyKey:true,requiresIfMatch:false,
				permission:"",typeRequest:typeof(JsonObject),typeResponse:typeof(JsonObject)),
			update:new ApiOperation("updateReactivation","PUT","/reactivations/{ReactivationNum}","1.0",needsToken:true,takesIdempotencyKey:false,requiresIfMatch:true,
				permission:"",typeRequest:typeof(JsonObject),typeResponse:typeof(JsonObject)),
			delete:new ApiOperation("deleteReactivation","DELETE","/reactivations/{ReactivationNum}","1.0",needsToken:true,takesIdempotencyKey:false,requiresIfMatch:true,
				permission:"",typeRequest:null,typeResponse:null));

		///<summary>A referral of a patient. Its place in the list (ItemOrder) is the API's.</summary>
		public static ApiRowTable RefAttach { get; }=new ApiRowTable(typeof(OpenPmsDentalBusiness.RefAttach),"refattach","/refattaches","RefAttachNum",new[] {
			new ApiRowColumn("RefAttachNum",ApiRowKind.Key,ApiRowUse.None),
			new ApiRowColumn("ReferralNum",ApiRowKind.Key,ApiRowUse.Create|ApiRowUse.Update,isNullable:true),
			new ApiRowColumn("PatNum",ApiRowKind.Key,ApiRowUse.Create,isNullable:true),
			new ApiRowColumn("ItemOrder",ApiRowKind.Whole,ApiRowUse.None),
			new ApiRowColumn("RefDate",ApiRowKind.Date,ApiRowUse.Create|ApiRowUse.Update,isNullable:true),
			new ApiRowColumn("RefType",ApiRowKind.Enum,ApiRowUse.Create|ApiRowUse.Update,apiRowEnum:_enumReferralType),
			new ApiRowColumn("RefToStatus",ApiRowKind.Enum,ApiRowUse.Create|ApiRowUse.Update,apiRowEnum:_enumReferralToStatus),
			new ApiRowColumn("Note",ApiRowKind.Text,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("IsTransitionOfCare",ApiRowKind.YesNo,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("ProcNum",ApiRowKind.Key,ApiRowUse.Create|ApiRowUse.Update,isNullable:true),
			new ApiRowColumn("DateProcComplete",ApiRowKind.Date,ApiRowUse.Create|ApiRowUse.Update,isNullable:true),
			new ApiRowColumn("ProvNum",ApiRowKind.Key,ApiRowUse.Create|ApiRowUse.Update,isNullable:true),
			new ApiRowColumn("DateTStamp",ApiRowKind.DateTime,ApiRowUse.None,isNullable:true),
		},
			get:new ApiOperation("getRefAttach","GET","/refattaches/{RefAttachNum}","1.0",needsToken:true,takesIdempotencyKey:false,requiresIfMatch:false,
				permission:"FamilyModule,ChartModule",typeRequest:null,typeResponse:typeof(JsonObject)),
			create:new ApiOperation("createRefAttach","POST","/refattaches","1.0",needsToken:true,takesIdempotencyKey:true,requiresIfMatch:false,
				permission:"RefAttachAdd",typeRequest:typeof(JsonObject),typeResponse:typeof(JsonObject)),
			update:new ApiOperation("updateRefAttach","PUT","/refattaches/{RefAttachNum}","1.0",needsToken:true,takesIdempotencyKey:false,requiresIfMatch:true,
				permission:"RefAttachAdd",typeRequest:typeof(JsonObject),typeResponse:typeof(JsonObject)),
			delete:new ApiOperation("deleteRefAttach","DELETE","/refattaches/{RefAttachNum}","1.0",needsToken:true,takesIdempotencyKey:false,requiresIfMatch:true,
				permission:"RefAttachDelete",typeRequest:null,typeResponse:null));

		///<summary>A relationship.</summary>
		public static ApiRowTable Guardian { get; }=new ApiRowTable(typeof(OpenPmsDentalBusiness.Guardian),"guardian","/guardians","GuardianNum",new[] {
			new ApiRowColumn("GuardianNum",ApiRowKind.Key,ApiRowUse.None),
			new ApiRowColumn("PatNumChild",ApiRowKind.Key,ApiRowUse.Create,isNullable:true),
			new ApiRowColumn("PatNumGuardian",ApiRowKind.Key,ApiRowUse.Create,isNullable:true),
			new ApiRowColumn("Relationship",ApiRowKind.Enum,ApiRowUse.Create|ApiRowUse.Update,apiRowEnum:_enumGuardianRelationship),
			new ApiRowColumn("IsGuardian",ApiRowKind.YesNo,ApiRowUse.Create|ApiRowUse.Update),
		},
			get:new ApiOperation("getGuardian","GET","/guardians/{GuardianNum}","1.0",needsToken:true,takesIdempotencyKey:false,requiresIfMatch:false,
				permission:"FamilyModule",typeRequest:null,typeResponse:typeof(JsonObject)),
			create:new ApiOperation("createGuardian","POST","/guardians","1.0",needsToken:true,takesIdempotencyKey:true,requiresIfMatch:false,
				permission:"PatientEdit",typeRequest:typeof(JsonObject),typeResponse:typeof(JsonObject)),
			update:new ApiOperation("updateGuardian","PUT","/guardians/{GuardianNum}","1.0",needsToken:true,takesIdempotencyKey:false,requiresIfMatch:true,
				permission:"PatientEdit",typeRequest:typeof(JsonObject),typeResponse:typeof(JsonObject)),
			delete:new ApiOperation("deleteGuardian","DELETE","/guardians/{GuardianNum}","1.0",needsToken:true,takesIdempotencyKey:false,requiresIfMatch:true,
				permission:"PatientEdit",typeRequest:null,typeResponse:null));

		///<summary>A popup.</summary>
		public static ApiRowTable Popup { get; }=new ApiRowTable(typeof(OpenPmsDentalBusiness.Popup),"popup","/popups","PopupNum",new[] {
			new ApiRowColumn("PopupNum",ApiRowKind.Key,ApiRowUse.None),
			new ApiRowColumn("PatNum",ApiRowKind.Key,ApiRowUse.Create,isNullable:true),
			new ApiRowColumn("Description",ApiRowKind.Text,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("IsDisabled",ApiRowKind.YesNo,ApiRowUse.None),
			new ApiRowColumn("PopupLevel",ApiRowKind.Enum,ApiRowUse.Create|ApiRowUse.Update,apiRowEnum:_enumEnumPopupLevel),
			new ApiRowColumn("UserNum",ApiRowKind.Key,ApiRowUse.None,isNullable:true),
			new ApiRowColumn("DateTimeEntry",ApiRowKind.DateTime,ApiRowUse.None,isNullable:true),
			new ApiRowColumn("IsArchived",ApiRowKind.YesNo,ApiRowUse.Update),
			new ApiRowColumn("PopupNumArchive",ApiRowKind.Key,ApiRowUse.None,isNullable:true),
			new ApiRowColumn("DateTimeDisabled",ApiRowKind.DateTime,ApiRowUse.Create|ApiRowUse.Update,isNullable:true),
		},
			get:new ApiOperation("getPopup","GET","/popups/{PopupNum}","1.0",needsToken:true,takesIdempotencyKey:false,requiresIfMatch:false,
				permission:"FamilyModule,AppointmentsModule,ChartModule,AccountModule",typeRequest:null,typeResponse:typeof(JsonObject)),
			create:new ApiOperation("createPopup","POST","/popups","1.0",needsToken:true,takesIdempotencyKey:true,requiresIfMatch:false,
				permission:"",typeRequest:typeof(JsonObject),typeResponse:typeof(JsonObject)),
			update:new ApiOperation("updatePopup","PUT","/popups/{PopupNum}","1.0",needsToken:true,takesIdempotencyKey:false,requiresIfMatch:true,
				permission:"",typeRequest:typeof(JsonObject),typeResponse:typeof(JsonObject)));

		///<summary>The longer notes. The family's financial note and the orthodontic chart's lock have operations of their own.</summary>
		public static ApiRowTable PatientNote { get; }=new ApiRowTable(typeof(OpenPmsDentalBusiness.PatientNote),"patientnote","/patientnotes","PatNum",new[] {
			new ApiRowColumn("PatNum",ApiRowKind.Key,ApiRowUse.None,isNullable:true),
			new ApiRowColumn("FamFinancial",ApiRowKind.Text,ApiRowUse.None),
			new ApiRowColumn("Medical",ApiRowKind.Text,ApiRowUse.Update),
			new ApiRowColumn("Service",ApiRowKind.Text,ApiRowUse.Update),
			new ApiRowColumn("MedicalComp",ApiRowKind.Text,ApiRowUse.Update),
			new ApiRowColumn("Treatment",ApiRowKind.Text,ApiRowUse.Update),
			new ApiRowColumn("ICEName",ApiRowKind.Text,ApiRowUse.Update),
			new ApiRowColumn("ICEPhone",ApiRowKind.Text,ApiRowUse.Update),
			new ApiRowColumn("OrthoMonthsTreatOverride",ApiRowKind.Whole,ApiRowUse.Update),
			new ApiRowColumn("DateOrthoPlacementOverride",ApiRowKind.Date,ApiRowUse.Update,isNullable:true),
			new ApiRowColumn("SecDateTEntry",ApiRowKind.DateTime,ApiRowUse.None,isNullable:true),
			new ApiRowColumn("SecDateTEdit",ApiRowKind.DateTime,ApiRowUse.None,isNullable:true),
			new ApiRowColumn("Consent",ApiRowKind.Flags,ApiRowUse.Update,apiRowEnum:_enumPatConsentFlags),
			new ApiRowColumn("UserNumOrthoLocked",ApiRowKind.Key,ApiRowUse.None,isNullable:true),
			new ApiRowColumn("Pronoun",ApiRowKind.Enum,ApiRowUse.Update,apiRowEnum:_enumPronounPreferred),
		},
			get:new ApiOperation("getPatientNote","GET","/patientnotes/{PatNum}","1.0",needsToken:true,takesIdempotencyKey:false,requiresIfMatch:false,
				permission:"FamilyModule,ChartModule,AppointmentsModule,AccountModule",typeRequest:null,typeResponse:typeof(JsonObject)),
			update:new ApiOperation("updatePatientNote","PUT","/patientnotes/{PatNum}","1.0",needsToken:true,takesIdempotencyKey:false,requiresIfMatch:true,
				permission:"PatientEdit,ChartModule,AccountModule",typeRequest:typeof(JsonObject),typeResponse:typeof(JsonObject)),
			notServed:new Dictionary<string,string> {
				["ApptPhone"]="nothing uses it",
			});

		///<summary>A referral source. Its clinics are sent beside the columns.</summary>
		public static ApiRowTable Referral { get; }=new ApiRowTable(typeof(OpenPmsDentalBusiness.Referral),"referral","/referrals","ReferralNum",new[] {
			new ApiRowColumn("ReferralNum",ApiRowKind.Key,ApiRowUse.None),
			new ApiRowColumn("LName",ApiRowKind.Text,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("FName",ApiRowKind.Text,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("MName",ApiRowKind.Text,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("SSN",ApiRowKind.Text,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("UsingTIN",ApiRowKind.YesNo,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("Specialty",ApiRowKind.Key,ApiRowUse.Create|ApiRowUse.Update,isNullable:true),
			new ApiRowColumn("ST",ApiRowKind.Text,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("Telephone",ApiRowKind.Text,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("Address",ApiRowKind.Text,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("Address2",ApiRowKind.Text,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("City",ApiRowKind.Text,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("Zip",ApiRowKind.Text,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("Note",ApiRowKind.Text,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("Phone2",ApiRowKind.Text,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("IsHidden",ApiRowKind.YesNo,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("NotPerson",ApiRowKind.YesNo,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("Title",ApiRowKind.Text,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("EMail",ApiRowKind.Text,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("PatNum",ApiRowKind.Key,ApiRowUse.Create|ApiRowUse.Update,isNullable:true),
			new ApiRowColumn("NationalProvID",ApiRowKind.Text,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("Slip",ApiRowKind.Key,ApiRowUse.Create|ApiRowUse.Update,isNullable:true),
			new ApiRowColumn("IsDoctor",ApiRowKind.YesNo,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("IsTrustedDirect",ApiRowKind.YesNo,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("DateTStamp",ApiRowKind.DateTime,ApiRowUse.None,isNullable:true),
			new ApiRowColumn("IsPreferred",ApiRowKind.YesNo,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("BusinessName",ApiRowKind.Text,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("DisplayNote",ApiRowKind.Text,ApiRowUse.Create|ApiRowUse.Update),
		},
			get:new ApiOperation("getReferral","GET","/referrals/{ReferralNum}","1.0",needsToken:true,takesIdempotencyKey:false,requiresIfMatch:false,
				permission:"",typeRequest:null,typeResponse:typeof(JsonObject)),
			create:new ApiOperation("createReferral","POST","/referrals","1.0",needsToken:true,takesIdempotencyKey:true,requiresIfMatch:false,
				permission:"ReferralAdd",typeRequest:typeof(JsonObject),typeResponse:typeof(JsonObject)),
			update:new ApiOperation("updateReferral","PUT","/referrals/{ReferralNum}","1.0",needsToken:true,takesIdempotencyKey:false,requiresIfMatch:true,
				permission:"ReferralEdit",typeRequest:typeof(JsonObject),typeResponse:typeof(JsonObject)),
			delete:new ApiOperation("deleteReferral","DELETE","/referrals/{ReferralNum}","1.0",needsToken:true,takesIdempotencyKey:false,requiresIfMatch:true,
				permission:"ReferralEdit",typeRequest:null,typeResponse:null));

		///<summary>The patient. What other areas keep (balances, HasIns, ImageFolder) is no save's.</summary>
		public static ApiRowTable Patient { get; }=new ApiRowTable(typeof(OpenPmsDentalBusiness.Patient),"patient","/patients","PatNum",new[] {
			new ApiRowColumn("PatNum",ApiRowKind.Key,ApiRowUse.None),
			new ApiRowColumn("LName",ApiRowKind.Text,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("FName",ApiRowKind.Text,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("MiddleI",ApiRowKind.Text,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("Preferred",ApiRowKind.Text,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("PatStatus",ApiRowKind.Enum,ApiRowUse.Create|ApiRowUse.Update,apiRowEnum:_enumPatientStatus),
			new ApiRowColumn("Gender",ApiRowKind.Enum,ApiRowUse.Create|ApiRowUse.Update,apiRowEnum:_enumPatientGender),
			new ApiRowColumn("Position",ApiRowKind.Enum,ApiRowUse.Create|ApiRowUse.Update,apiRowEnum:_enumPatientPosition),
			new ApiRowColumn("Birthdate",ApiRowKind.Date,ApiRowUse.Create|ApiRowUse.Update,isNullable:true),
			new ApiRowColumn("SSN",ApiRowKind.Text,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("Address",ApiRowKind.Text,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("Address2",ApiRowKind.Text,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("City",ApiRowKind.Text,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("State",ApiRowKind.Text,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("Zip",ApiRowKind.Text,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("HmPhone",ApiRowKind.Text,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("WkPhone",ApiRowKind.Text,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("WirelessPhone",ApiRowKind.Text,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("Guarantor",ApiRowKind.Key,ApiRowUse.Create|ApiRowUse.Update,isNullable:true),
			new ApiRowColumn("CreditType",ApiRowKind.Text,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("Email",ApiRowKind.Text,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("Salutation",ApiRowKind.Text,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("EstBalance",ApiRowKind.Money,ApiRowUse.None),
			new ApiRowColumn("PriProv",ApiRowKind.Key,ApiRowUse.Create|ApiRowUse.Update,isNullable:true),
			new ApiRowColumn("SecProv",ApiRowKind.Key,ApiRowUse.Create|ApiRowUse.Update,isNullable:true),
			new ApiRowColumn("FeeSched",ApiRowKind.Key,ApiRowUse.Create|ApiRowUse.Update,isNullable:true),
			new ApiRowColumn("BillingType",ApiRowKind.Key,ApiRowUse.Create|ApiRowUse.Update,isNullable:true),
			new ApiRowColumn("ImageFolder",ApiRowKind.Text,ApiRowUse.None),
			new ApiRowColumn("AddrNote",ApiRowKind.Text,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("FamFinUrgNote",ApiRowKind.Text,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("MedUrgNote",ApiRowKind.Text,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("ApptModNote",ApiRowKind.Text,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("StudentStatus",ApiRowKind.Text,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("SchoolName",ApiRowKind.Text,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("ChartNumber",ApiRowKind.Text,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("MedicaidID",ApiRowKind.Text,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("Bal_0_30",ApiRowKind.Money,ApiRowUse.None),
			new ApiRowColumn("Bal_31_60",ApiRowKind.Money,ApiRowUse.None),
			new ApiRowColumn("Bal_61_90",ApiRowKind.Money,ApiRowUse.None),
			new ApiRowColumn("BalOver90",ApiRowKind.Money,ApiRowUse.None),
			new ApiRowColumn("InsEst",ApiRowKind.Money,ApiRowUse.None),
			new ApiRowColumn("BalTotal",ApiRowKind.Money,ApiRowUse.None),
			new ApiRowColumn("EmployerNum",ApiRowKind.Key,ApiRowUse.Create|ApiRowUse.Update,isNullable:true),
			new ApiRowColumn("County",ApiRowKind.Text,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("GradeLevel",ApiRowKind.Enum,ApiRowUse.Create|ApiRowUse.Update,apiRowEnum:_enumPatientGrade),
			new ApiRowColumn("Urgency",ApiRowKind.Enum,ApiRowUse.Create|ApiRowUse.Update,apiRowEnum:_enumTreatmentUrgency),
			new ApiRowColumn("DateFirstVisit",ApiRowKind.Date,ApiRowUse.Create|ApiRowUse.Update,isNullable:true),
			new ApiRowColumn("ClinicNum",ApiRowKind.Key,ApiRowUse.Create|ApiRowUse.Update,isNullable:true),
			new ApiRowColumn("HasIns",ApiRowKind.Text,ApiRowUse.None),
			new ApiRowColumn("TrophyFolder",ApiRowKind.Text,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("PlannedIsDone",ApiRowKind.YesNo,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("Premed",ApiRowKind.YesNo,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("Ward",ApiRowKind.Text,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("PreferConfirmMethod",ApiRowKind.Enum,ApiRowUse.Create|ApiRowUse.Update,apiRowEnum:_enumContactMethod),
			new ApiRowColumn("PreferContactMethod",ApiRowKind.Enum,ApiRowUse.Create|ApiRowUse.Update,apiRowEnum:_enumContactMethod),
			new ApiRowColumn("PreferRecallMethod",ApiRowKind.Enum,ApiRowUse.Create|ApiRowUse.Update,apiRowEnum:_enumContactMethod),
			new ApiRowColumn("SchedBeforeTime",ApiRowKind.Time,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("SchedAfterTime",ApiRowKind.Time,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("SchedDayOfWeek",ApiRowKind.Whole,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("Language",ApiRowKind.Text,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("AdmitDate",ApiRowKind.Date,ApiRowUse.Create|ApiRowUse.Update,isNullable:true),
			new ApiRowColumn("Title",ApiRowKind.Text,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("PayPlanDue",ApiRowKind.Money,ApiRowUse.None),
			new ApiRowColumn("SiteNum",ApiRowKind.Key,ApiRowUse.Create|ApiRowUse.Update,isNullable:true),
			new ApiRowColumn("DateTStamp",ApiRowKind.DateTime,ApiRowUse.None,isNullable:true),
			new ApiRowColumn("ResponsParty",ApiRowKind.Key,ApiRowUse.Create|ApiRowUse.Update,isNullable:true),
			new ApiRowColumn("CanadianEligibilityCode",ApiRowKind.Whole,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("AskToArriveEarly",ApiRowKind.Whole,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("PreferContactConfidential",ApiRowKind.Enum,ApiRowUse.Create|ApiRowUse.Update,apiRowEnum:_enumContactMethod),
			new ApiRowColumn("SuperFamily",ApiRowKind.Key,ApiRowUse.Create|ApiRowUse.Update,isNullable:true),
			new ApiRowColumn("TxtMsgOk",ApiRowKind.Enum,ApiRowUse.Create|ApiRowUse.Update,apiRowEnum:_enumYN),
			new ApiRowColumn("SmokingSnoMed",ApiRowKind.Text,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("Country",ApiRowKind.Text,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("DateTimeDeceased",ApiRowKind.DateTime,ApiRowUse.Create|ApiRowUse.Update,isNullable:true),
			new ApiRowColumn("BillingCycleDay",ApiRowKind.Whole,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("SecUserNumEntry",ApiRowKind.Key,ApiRowUse.None,isNullable:true),
			new ApiRowColumn("SecDateEntry",ApiRowKind.Date,ApiRowUse.None,isNullable:true),
			new ApiRowColumn("HasSuperBilling",ApiRowKind.YesNo,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("HasSignedTil",ApiRowKind.YesNo,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("ShortCodeOptIn",ApiRowKind.Enum,ApiRowUse.Create|ApiRowUse.Update,apiRowEnum:_enumYN),
		},
			get:new ApiOperation("getPatient","GET","/patients/{PatNum}","1.0",needsToken:true,takesIdempotencyKey:false,requiresIfMatch:false,
				permission:"FamilyModule,AppointmentsModule,ChartModule,AccountModule,TPModule",typeRequest:null,typeResponse:typeof(JsonObject)),
			create:new ApiOperation("createPatient","POST","/patients","1.0",needsToken:true,takesIdempotencyKey:true,requiresIfMatch:false,
				permission:"PatientEdit",typeRequest:typeof(JsonObject),typeResponse:typeof(JsonObject)),
			update:new ApiOperation("updatePatient","PUT","/patients/{PatNum}","1.0",needsToken:true,takesIdempotencyKey:false,requiresIfMatch:true,
				permission:"PatientEdit,AppointmentsModule,ChartModule,AccountModule",typeRequest:typeof(JsonObject),typeResponse:typeof(JsonObject)),
			delete:new ApiOperation("deletePatient","DELETE","/patients/{PatNum}","1.0",needsToken:true,takesIdempotencyKey:false,requiresIfMatch:true,
				permission:"PatientEdit",typeRequest:null,typeResponse:null),
			notServed:new Dictionary<string,string> {
				["DiscountPlanNum"]="the specification never serves it",
				["EmploymentNote"]="the specification never serves it",
				["PatNumCloneFrom"]="the specification never serves it",
				["SecurityHash"]="the specification never serves it",
			});

		public static IReadOnlyList<ApiRowTable> All { get; }=new[] { PatField,PatRestriction,EhrPatient,Employer,PayorType,Question,FormPat,Reactivation,RefAttach,Guardian,Popup,PatientNote,Referral,Patient };

		public static ApiRowTable Get(Type typeRow) {
			return All.First(x => x.TypeRow==typeRow);
		}
	}
}
