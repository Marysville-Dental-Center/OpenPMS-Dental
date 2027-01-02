using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Reflection;
using System.Text;
using CodeBase;
using OpenPmsDentalBusiness.Api.Clinical;
using OpenPmsDentalBusiness.Api.Rows;

namespace OpenPmsDentalBusiness{
	///<summary></summary>
	public class EhrTriggers{
		//If this table type will exist as cached data, uncomment the CachePattern region below and edit.
		/*
		#region CachePattern

		private class EhrTriggerCache : CacheListAbs<EhrTrigger> {
			protected override List<EhrTrigger> GetCacheFromDb() {
				string command="SELECT * FROM EhrTrigger ORDER BY ItemOrder";
				return Crud.EhrTriggerCrud.SelectMany(command);
			}
			protected override List<EhrTrigger> TableToList(DataTable table) {
				return Crud.EhrTriggerCrud.TableToList(table);
			}
			protected override EhrTrigger Copy(EhrTrigger EhrTrigger) {
				return EhrTrigger.Clone();
			}
			protected override DataTable ListToTable(List<EhrTrigger> listEhrTriggers) {
				return Crud.EhrTriggerCrud.ListToTable(listEhrTriggers,"EhrTrigger");
			}
			protected override void FillCacheIfNeeded() {
				EhrTriggers.GetTableFromCache(false);
			}
			protected override bool IsInListShort(EhrTrigger EhrTrigger) {
				return !EhrTrigger.IsHidden;
			}
		}
		
		///<summary>The object that accesses the cache in a thread-safe manner.</summary>
		private static EhrTriggerCache _EhrTriggerCache=new EhrTriggerCache();

		///<summary>A list of all EhrTriggers. Returns a deep copy.</summary>
		public static List<EhrTrigger> ListDeep {
			get {
				return _EhrTriggerCache.ListDeep;
			}
		}

		///<summary>A list of all visible EhrTriggers. Returns a deep copy.</summary>
		public static List<EhrTrigger> ListShortDeep {
			get {
				return _EhrTriggerCache.ListShortDeep;
			}
		}

		///<summary>A list of all EhrTriggers. Returns a shallow copy.</summary>
		public static List<EhrTrigger> ListShallow {
			get {
				return _EhrTriggerCache.ListShallow;
			}
		}

		///<summary>A list of all visible EhrTriggers. Returns a shallow copy.</summary>
		public static List<EhrTrigger> ListShort {
			get {
				return _EhrTriggerCache.ListShallowShort;
			}
		}

		///<summary>Refreshes the cache and returns it as a DataTable. This will refresh the ClientWeb's cache and the ServerWeb's cache.</summary>
		public static DataTable RefreshCache() {
			return GetTableFromCache(true);
		}

		///<summary>Fills the local cache with the passed in DataTable.</summary>
		public static void FillCacheFromTable(DataTable table) {
			_EhrTriggerCache.FillCacheFromTable(table);
		}

		///<summary>Always refreshes the ClientWeb's cache.</summary>
		public static DataTable GetTableFromCache(bool doRefreshCache) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				DataTable table=Meth.GetTable(MethodBase.GetCurrentMethod(),doRefreshCache);
				_EhrTriggerCache.FillCacheFromTable(table);
				return table;
			}
			return _EhrTriggerCache.GetTableFromCache(doRefreshCache);
		}

		#endregion
		*/

		public static List<EhrTrigger> GetAll() {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<EhrTrigger>>(MethodBase.GetCurrentMethod());
			}
			if(Api.ApiRouting.IsReadRouted(Api.ApiArea.Clinical)) {//READS-SETUP
				return ApiRows.List<EhrTrigger>();
			}
			string command="SELECT * FROM ehrtrigger";
			return Crud.EhrTriggerCrud.SelectMany(command);
		}

		#region TriggerMatch

		///<summary>This is the first step of automation, this checks to see if the passed in object matches any related trigger conditions.</summary>
		public static List<CDSIntervention> TriggerMatch(DiseaseDef diseaseDef,Patient patCur,bool isNew=false) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<CDSIntervention>>(MethodBase.GetCurrentMethod(),diseaseDef,patCur,isNew);
			}
			return TriggerMatch((object)diseaseDef,patCur,isNew);
		}

		///<summary>This is the first step of automation, this checks to see if the passed in object matches any related trigger conditions.</summary>
		public static List<CDSIntervention> TriggerMatch(ICD9 icd9,Patient patCur,bool isNew=false) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<CDSIntervention>>(MethodBase.GetCurrentMethod(),icd9,patCur,isNew);
			}
			return TriggerMatch((object)icd9,patCur,isNew);
		}

		///<summary>This is the first step of automation, this checks to see if the passed in object matches any related trigger conditions.</summary>
		public static List<CDSIntervention> TriggerMatch(Icd10 icd10,Patient patCur,bool isNew=false) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<CDSIntervention>>(MethodBase.GetCurrentMethod(),icd10,patCur,isNew);
			}
			return TriggerMatch((object)icd10,patCur,isNew);
		}

		///<summary>This is the first step of automation, this checks to see if the passed in object matches any related trigger conditions.</summary>
		public static List<CDSIntervention> TriggerMatch(Snomed snomed,Patient patCur,bool isNew=false) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<CDSIntervention>>(MethodBase.GetCurrentMethod(),snomed,patCur,isNew);
			}
			return TriggerMatch((object)snomed,patCur,isNew);
		}

		///<summary>This is the first step of automation, this checks to see if the passed in object matches any related trigger conditions.</summary>
		public static List<CDSIntervention> TriggerMatch(Medication medication,Patient patCur,bool isNew=false) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<CDSIntervention>>(MethodBase.GetCurrentMethod(),medication,patCur,isNew);
			}
			return TriggerMatch((object)medication,patCur,isNew);
		}

		///<summary>This is the first step of automation, this checks to see if the passed in object matches any related trigger conditions.</summary>
		public static List<CDSIntervention> TriggerMatch(RxNorm rxNorm,Patient patCur,bool isNew=false) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<CDSIntervention>>(MethodBase.GetCurrentMethod(),rxNorm,patCur,isNew);
			}
			return TriggerMatch((object)rxNorm,patCur,isNew);
		}

		///<summary>This is the first step of automation, this checks to see if the passed in object matches any related trigger conditions.</summary>
		public static List<CDSIntervention> TriggerMatch(Cvx cvx,Patient patCur,bool isNew=false) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<CDSIntervention>>(MethodBase.GetCurrentMethod(),cvx,patCur,isNew);
			}
			return TriggerMatch((object)cvx,patCur,isNew);
		}

		///<summary>This is the first step of automation, this checks to see if the passed in object matches any related trigger conditions.</summary>
		public static List<CDSIntervention> TriggerMatch(AllergyDef allergyDef,Patient patCur,bool isNew=false) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<CDSIntervention>>(MethodBase.GetCurrentMethod(),allergyDef,patCur,isNew);
			}
			return TriggerMatch((object)allergyDef,patCur,isNew);
		}

		///<summary>This is the first step of automation, this checks to see if the passed in object matches any related trigger conditions.</summary>
		public static List<CDSIntervention> TriggerMatch(EhrLabResult ehrLabResult,Patient patCur,bool isNew=false) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<CDSIntervention>>(MethodBase.GetCurrentMethod(),ehrLabResult,patCur,isNew);
			}
			return TriggerMatch((object)ehrLabResult,patCur,isNew);
		}

		///<summary>This is the first step of automation, this checks to see if the passed in object matches any related trigger conditions.</summary>
		public static List<CDSIntervention> TriggerMatch(Patient patientTrigger,Patient patCur,bool isNew=false) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<CDSIntervention>>(MethodBase.GetCurrentMethod(),patientTrigger,patCur,isNew);
			}
			return TriggerMatch((object)patientTrigger,patCur,isNew);
		}

		///<summary>This is the first step of automation, this checks to see if the passed in object matches any related trigger conditions.</summary>
		public static List<CDSIntervention> TriggerMatch(Vitalsign vitalsign,Patient patCur,bool isNew=false) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<CDSIntervention>>(MethodBase.GetCurrentMethod(),vitalsign,patCur,isNew);
			}
			return TriggerMatch((object)vitalsign,patCur,isNew);
		}

		///<summary>The rules that hold when this is entered for the patient, each with its text and what FormInfobutton can look up. Empty when none does. Which hold: EhrTriggerMatcher. isNew: it is being added, and may not
		///be stored yet.</summary>
		private static List<CDSIntervention> TriggerMatch(object triggerObject,Patient patCur,bool isNew) {
			Meth.NoCheckMiddleTierRole();
			if(Api.ApiRouting.IsReadRouted(Api.ApiArea.Clinical)) {//READS-CLINICAL
				return RuleMatches.Get(patCur.PatNum,new[] { triggerObject },isNew)[0];
			}
			List<EhrTrigger> listEhrTriggers=GetAll();
			if(triggerObject==null || listEhrTriggers.Count==0) {
				return new List<CDSIntervention>();
			}
			EhrTriggerPatient ehrTriggerPatient=GetPatientFacts(triggerObject as Patient??patCur,patCur.PatNum,listEhrTriggers.Exists(x => x.Cardinality!=MatchCardinality.One));
			List<EhrTriggerMatch> listEhrTriggerMatches=EhrTriggerMatcher.Match(triggerObject,isNew,listEhrTriggers,ehrTriggerPatient,GetNames());
			return listEhrTriggerMatches.Select(x => new CDSIntervention { EhrTrigger=x.EhrTrigger,InterventionMessage=x.Message,TriggerObjects=ConvertListToKnowledgeRequests(x.ListObjects) }).ToList();
		}

		///<summary>The same for several that are entered together, as when a list is reconciled: for each, in the same order, the rules that hold, an empty list when none does. Each is a DiseaseDef, Medication or AllergyDef; null for one
		///whose definition is gone.</summary>
		public static List<List<CDSIntervention>> TriggerMatchEach(IReadOnlyList<object> listTriggerObjects,Patient patCur) {
			Meth.NoCheckMiddleTierRole();
			if(Api.ApiRouting.IsReadRouted(Api.ApiArea.Clinical)) {//READS-CLINICAL
				return RuleMatches.Get(patCur.PatNum,listTriggerObjects,isNew:false);
			}
			return listTriggerObjects.Select(x => TriggerMatch(x,patCur,isNew:false)).ToList();
		}
		#endregion

		///<summary>PARITY-WEB: the rules that hold now for what the patient has: listObjects are DiseaseDef, Medication, RxNorm and AllergyDef. A rule that holds for several of them with the same words is there once.</summary>
		public static List<CDSIntervention> GetHoldingNow(IReadOnlyList<object> listObjects,Patient patient) {
			Meth.NoCheckMiddleTierRole();
			return TriggerMatchEach(listObjects,patient).SelectMany(x => x).GroupBy(x => (x.EhrTrigger.EhrTriggerNum,x.InterventionMessage)).Select(x => x.First()).ToList();
		}

		///<summary>PARITY-WEB: takes one condition out of the rule's list of this name (ProblemDefNumList and so on). Each list is the conditions with a space before and after each, as the windows add them.</summary>
		public static void RemoveCondition(EhrTrigger ehrTrigger,string nameOfList,string condition) {
			Meth.NoCheckMiddleTierRole();
			System.Reflection.FieldInfo fieldInfo=typeof(EhrTrigger).GetField(nameOfList);
			List<string> listConditions=((string)fieldInfo.GetValue(ehrTrigger)).Split(new[] { ' ' },StringSplitOptions.RemoveEmptyEntries).ToList();
			listConditions.RemoveAll(x => x==condition);//one that was added twice is one condition
			fieldInfo.SetValue(ehrTrigger,string.Concat(listConditions.Select(x => " "+x+" ")));
		}

		///<summary>withRecords: false when no rule needs more than what is entered.</summary>
		private static EhrTriggerPatient GetPatientFacts(Patient patient,long patNum,bool withRecords) {
			Meth.NoCheckMiddleTierRole();
			EhrTriggerPatient ehrTriggerPatient=new EhrTriggerPatient { Age=patient.AgeTold==null && patient.Birthdate.Year<1880 ? (int?)null : patient.Age,Gender=patient.Gender };
			if(!withRecords) {
				return ehrTriggerPatient;
			}
			ehrTriggerPatient.ListDiseaseDefs=Diseases.Refresh(patNum,true).Select(x => DiseaseDefs.GetItem(x.DiseaseDefNum)).Where(x => x!=null).ToList();//an old problem's definition can be gone
			ehrTriggerPatient.ListMedicationPats=MedicationPats.Refresh(patNum,false);
			List<Allergy> listAllergies=Allergies.GetAll(patNum,false);
			if(listAllergies.Count>0) {
				List<AllergyDef> listAllergyDefs=AllergyDefs.GetAll(includeHidden:true);
				ehrTriggerPatient.ListAllergyDefs=listAllergies.Select(x => listAllergyDefs.Find(y => y.AllergyDefNum==x.AllergyDefNum)).Where(x => x!=null).ToList();
			}
			ehrTriggerPatient.ListEhrLabResults=EhrLabs.GetAllForPat(patNum).SelectMany(x => x.ListEhrLabResults).ToList();
			return ehrTriggerPatient;
		}

		private static EhrTriggerNames GetNames() {
			Meth.NoCheckMiddleTierRole();
			return new EhrTriggerNames { FuncGetIcd9=x => ICD9s.GetByCode(x)?.Description,FuncGetIcd10=x => Icd10s.GetByCode(x)?.Description,FuncGetSnomed=x => Snomeds.GetByCode(x)?.Description,
				FuncGetRxNorm=x => RxNorms.GetByRxCUI(x)?.Description,FuncGetLoinc=x => Loincs.GetByCode(x)?.NameShort,FuncGetMedication=x => Medications.GetMedication(x) };
		}

		///<summary>Turns a trigger object into a list of KnowledgeReqests that can be passed to FormInfoButton. The supported objects are DiseaseDef,
		///Medication, MedicationPat, ICD9, Icd10, Snomed, RxNorm, EhrLabResult, Loinc, and AllergyDef. If the passed in object is not one of these 
		///objects, this method will return an empty list.</summary>
		public static List<KnowledgeRequest> ConvertToKnowledgeRequests(object objectMatch) {
			Meth.NoCheckMiddleTierRole();
			List<KnowledgeRequest> listCDSTrigs=new List<KnowledgeRequest>();
			if(objectMatch==null) {//the definition of an old allergy or problem can be gone
				return listCDSTrigs;
			}
			KnowledgeRequest cdsTrig=new KnowledgeRequest();
			switch(objectMatch.GetType().Name) {
				case "DiseaseDef":
					cdsTrig=new KnowledgeRequest();
					cdsTrig.Type="Problem";
					cdsTrig.Code=POut.Long(((DiseaseDef)objectMatch).DiseaseDefNum);
					cdsTrig.CodeSystem=CodeSyst.ProblemDef;
					cdsTrig.Description=((DiseaseDef)objectMatch).DiseaseName;
					listCDSTrigs.Add(cdsTrig);
					if(((DiseaseDef)objectMatch).ICD9Code!="") {
						cdsTrig=new KnowledgeRequest();
						ICD9 icd9=ICD9s.GetByCode(((DiseaseDef)objectMatch).ICD9Code);
						cdsTrig.Type="Problem";
						cdsTrig.Code=((DiseaseDef)objectMatch).ICD9Code;
						cdsTrig.CodeSystem=CodeSyst.Icd9;
						cdsTrig.Description=icd9?.Description??((DiseaseDef)objectMatch).DiseaseName;//null when the list of codes was not imported
						listCDSTrigs.Add(cdsTrig);
					}
					if(((DiseaseDef)objectMatch).SnomedCode!="") {
						cdsTrig=new KnowledgeRequest();
						Snomed snomed=Snomeds.GetByCode(((DiseaseDef)objectMatch).SnomedCode);
						cdsTrig.Type="Problem";
						cdsTrig.Code=((DiseaseDef)objectMatch).SnomedCode;
						cdsTrig.CodeSystem=CodeSyst.Snomed;
						cdsTrig.Description=snomed?.Description??((DiseaseDef)objectMatch).DiseaseName;//null when the list of codes was not imported
						listCDSTrigs.Add(cdsTrig);
					}
					if(((DiseaseDef)objectMatch).Icd10Code!="") {
						cdsTrig=new KnowledgeRequest();
						Icd10 icd10=Icd10s.GetByCode(((DiseaseDef)objectMatch).Icd10Code);
						cdsTrig.Type="Problem";
						cdsTrig.Code=((DiseaseDef)objectMatch).Icd10Code;
						cdsTrig.CodeSystem=CodeSyst.Icd10;
						cdsTrig.Description=icd10?.Description??((DiseaseDef)objectMatch).DiseaseName;//null when the list of codes was not imported
						listCDSTrigs.Add(cdsTrig);
					}
					break;
				case "Medication":
					if(((Medication)objectMatch).RxCui!=0) {
						cdsTrig=new KnowledgeRequest();
						RxNorm rxNorm=RxNorms.GetByRxCUI(((Medication)objectMatch).RxCui.ToString());//null when the list of codes was not imported
						cdsTrig.Type="Medication";
						cdsTrig.Code=((Medication)objectMatch).RxCui.ToString();
						cdsTrig.CodeSystem=CodeSyst.RxNorm;
						cdsTrig.Description=rxNorm?.Description??((Medication)objectMatch).MedName;
						listCDSTrigs.Add(cdsTrig);
					}
					if(((Medication)objectMatch).RxCui==0) {
						cdsTrig=new KnowledgeRequest();
						cdsTrig.Type="Medication";
						cdsTrig.Code="";
						cdsTrig.CodeSystem=CodeSyst.None;
						cdsTrig.Description=((Medication)objectMatch).MedName;
						listCDSTrigs.Add(cdsTrig);
					}
					break;
				case "MedicationPat":
					if(((MedicationPat)objectMatch).RxCui!=0) {
						cdsTrig=new KnowledgeRequest();
						RxNorm rxNorm=RxNorms.GetByRxCUI(((MedicationPat)objectMatch).RxCui.ToString());//null when the list of codes was not imported
						cdsTrig.Type="Medication";
						cdsTrig.Code=((MedicationPat)objectMatch).RxCui.ToString();
						cdsTrig.CodeSystem=CodeSyst.RxNorm;
						cdsTrig.Description=rxNorm?.Description??((MedicationPat)objectMatch).MedDescript;
						listCDSTrigs.Add(cdsTrig);
					}
					if(((MedicationPat)objectMatch).MedDescript!="") {
						cdsTrig=new KnowledgeRequest();
						cdsTrig.Type="Medication";
						cdsTrig.Code="";
						cdsTrig.CodeSystem=CodeSyst.None;
						cdsTrig.Description=((MedicationPat)objectMatch).MedDescript;
						listCDSTrigs.Add(cdsTrig);
					}
					break;
				case "ICD9":
					cdsTrig=new KnowledgeRequest();
					ICD9 icd9Obj=(ICD9)objectMatch;
					cdsTrig.Type="Code";
					cdsTrig.Code=icd9Obj.ICD9Code;
					cdsTrig.CodeSystem=CodeSyst.Icd9;
					cdsTrig.Description=icd9Obj.Description;
					listCDSTrigs.Add(cdsTrig);
					break;
				case "Icd10":
					cdsTrig=new KnowledgeRequest();
					Icd10 icd10Obj=(Icd10)objectMatch;
					cdsTrig.Type="Problem";
					cdsTrig.Code=icd10Obj.Icd10Code;
					cdsTrig.CodeSystem=CodeSyst.Icd10;
					cdsTrig.Description=icd10Obj.Description;
					listCDSTrigs.Add(cdsTrig);
					break;
				case "Snomed":
					cdsTrig=new KnowledgeRequest();
					Snomed snomedObj=(Snomed)objectMatch;
					cdsTrig.Type="Code";
					cdsTrig.Code=snomedObj.SnomedCode;
					cdsTrig.CodeSystem=CodeSyst.Snomed;
					cdsTrig.Description=snomedObj.Description;
					listCDSTrigs.Add(cdsTrig);
					break;
				case "RxNorm":
					cdsTrig=new KnowledgeRequest();
					RxNorm rxNormObj=(RxNorm)objectMatch;
					cdsTrig.Type="Code";
					cdsTrig.Code=rxNormObj.RxCui;
					cdsTrig.CodeSystem=CodeSyst.RxNorm;
					cdsTrig.Description=rxNormObj.Description;
					listCDSTrigs.Add(cdsTrig);
					break;
				case "EhrLabResult":
					EhrLabResult ehrLabResultObj=(EhrLabResult)objectMatch;
					if(ehrLabResultObj.ObservationIdentifierID!="") {	
						cdsTrig=new KnowledgeRequest();
						cdsTrig.Type="Lab Result";
						cdsTrig.Code=ehrLabResultObj.ObservationIdentifierID;
						cdsTrig.CodeSystem=CodeSyst.Loinc;
						cdsTrig.Description=ehrLabResultObj.ObservationIdentifierText;
					}
					else if(ehrLabResultObj.ObservationIdentifierIDAlt!="") {
						cdsTrig=new KnowledgeRequest();
						cdsTrig.Type="Lab Result";
						cdsTrig.Code=ehrLabResultObj.ObservationIdentifierIDAlt;
						cdsTrig.CodeSystem=CodeSyst.Loinc;
						cdsTrig.Description=ehrLabResultObj.ObservationIdentifierTextAlt;
					}
					else {
						cdsTrig=new KnowledgeRequest();
						cdsTrig.Type="Lab Result";
						cdsTrig.Code="";
						cdsTrig.CodeSystem=CodeSyst.None;
						cdsTrig.Description="Unknown";
					}
					listCDSTrigs.Add(cdsTrig);
					break;
				case "Loinc":
					cdsTrig=new KnowledgeRequest();
					Loinc loincObj=(Loinc)objectMatch;
					cdsTrig.Type="Code";
					cdsTrig.Code=loincObj.LoincCode;
					cdsTrig.CodeSystem=CodeSyst.Loinc;
					cdsTrig.Description=loincObj.NameShort;
					listCDSTrigs.Add(cdsTrig);
					break;
				case "AllergyDef":
					cdsTrig=new KnowledgeRequest();
					AllergyDef allergyObj=(AllergyDef)objectMatch;
					cdsTrig.Type="Allergy";
					cdsTrig.Code=POut.Long(allergyObj.AllergyDefNum);
					cdsTrig.CodeSystem=CodeSyst.AllergyDef;
					cdsTrig.Description=allergyObj.Description;
					listCDSTrigs.Add(cdsTrig);
					break;
				default:
					//This is a CDS trigger that cannot be turned into a knowledge request such as Age or Vital Sign. This will simply not add this object to 
					//the list of knowledge requests.
					break;
			}
			return listCDSTrigs;
		}

		///<summary>Turns a list of trigger objects into a list of KnowledgeReqests that can be passed to FormInfoButton. The supported objects are 
		///DiseaseDef, Medication, MedicationPat, ICD9, Icd10, Snomed, RxNorm, EhrLabResult, Loinc, and AllergyDef. If none of the passed in objects are 
		///one of these objects, this method will return an empty list.</summary>
		public static List<KnowledgeRequest> ConvertListToKnowledgeRequests(List<object> listObjectMatches) {
			Meth.NoCheckMiddleTierRole();
			return listObjectMatches.SelectMany(x => ConvertToKnowledgeRequests(x)).ToList();
		}

		///<summary></summary>
		public static long Insert(EhrTrigger ehrTrigger) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				ehrTrigger.EhrTriggerNum=Meth.GetLong(MethodBase.GetCurrentMethod(),ehrTrigger);
				return ehrTrigger.EhrTriggerNum;
			}
			if(ClinicalCalls.IsRouted()) {//MA-ROUTE-CHART
				return ApiRows.Insert(ehrTrigger);
			}
			return Crud.EhrTriggerCrud.Insert(ehrTrigger);
		}

		///<summary></summary>
		public static void Update(EhrTrigger ehrTrigger) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),ehrTrigger);
				return;
			}
			if(ClinicalCalls.IsRouted()) {//MA-ROUTE-CHART
				ApiRows.Update(ehrTrigger);
				return;
			}
			Crud.EhrTriggerCrud.Update(ehrTrigger);
		}

		///<summary></summary>
		public static void Delete(long ehrTriggerNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),ehrTriggerNum);
				return;
			}
			if(ClinicalCalls.IsRouted()) {//MA-ROUTE-CHART
				HealthSaves.DeleteRow<EhrTrigger>(ehrTriggerNum);
				return;
			}
			string command= "DELETE FROM ehrtrigger WHERE EhrTriggerNum = "+POut.Long(ehrTriggerNum);
			Db.NonQ(command);
		}

		/*
		Only pull out the methods below as you need them.  Otherwise, leave them commented out.

		///<summary></summary>
		public static List<AutoTrigger> Refresh(long patNum){
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<AutoTrigger>>(MethodBase.GetCurrentMethod(),patNum);
			}
			string command="SELECT * FROM autotrigger WHERE PatNum = "+POut.Long(patNum);
			return Crud.AutoTriggerCrud.SelectMany(command);
		}

		///<summary>Gets one AutoTrigger from the db.</summary>
		public static AutoTrigger GetOne(long automationTriggerNum){
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT){
				return Meth.GetObject<AutoTrigger>(MethodBase.GetCurrentMethod(),automationTriggerNum);
			}
			return Crud.AutoTriggerCrud.SelectOne(automationTriggerNum);
		}

		///<summary></summary>
		public static long Insert(AutoTrigger autoTrigger){
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT){
				autoTrigger.AutomationTriggerNum=Meth.GetLong(MethodBase.GetCurrentMethod(),autoTrigger);
				return autoTrigger.AutomationTriggerNum;
			}
			return Crud.AutoTriggerCrud.Insert(autoTrigger);
		}

		///<summary></summary>
		public static void Update(AutoTrigger autoTrigger){
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT){
				Meth.GetVoid(MethodBase.GetCurrentMethod(),autoTrigger);
				return;
			}
			Crud.AutoTriggerCrud.Update(autoTrigger);
		}
		*/
	}
}