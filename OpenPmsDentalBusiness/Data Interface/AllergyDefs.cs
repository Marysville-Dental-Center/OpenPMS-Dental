using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Text;
using OpenPmsDentalBusiness.Api.Clinical;
using OpenPmsDentalBusiness.Api.Rows;
using OpenPmsDentalBusiness.Api.PatientsArea;

namespace OpenPmsDentalBusiness{
	///<summary></summary>
	public class AllergyDefs{
		///<summary>Gets one AllergyDef from the db.</summary>
		public static AllergyDef GetOne(long allergyDefNum){
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT){
				return Meth.GetObject<AllergyDef>(MethodBase.GetCurrentMethod(),allergyDefNum);
			}
			if(Api.ApiRouting.IsReadRouted(Api.ApiArea.Clinical)) {//READS-SETUP
				return ApiRows.Get<AllergyDef>(allergyDefNum);
			}
			return Crud.AllergyDefCrud.SelectOne(allergyDefNum);
		}

		///<summary>Gets one AllergyDef matching the specified allergyDefNum from the list passed in. If none found will search the db for a matching allergydef. Returns null if not found in the db.</summary>
		public static AllergyDef GetOne(long allergyDefNum, List<AllergyDef> listAllergyDefs) {
			Meth.NoCheckMiddleTierRole();
			for(int i=0;i<listAllergyDefs.Count;i++) {
				if(allergyDefNum==listAllergyDefs[i].AllergyDefNum) {
					return listAllergyDefs[i];//Gets the allergydef matching the allergy so we can use it to populate the grid
				}
			}
			return GetOne(allergyDefNum);
		}

		///<summary>The definitions to pick from for a patient's allergy: the visible ones, and the allergy's own at the end when it is hidden, so that saving the allergy never
		///changes it to another one.  Without its own when that no longer exists.</summary>
		public static List<AllergyDef> GetListForAllergy(long allergyDefNum) {
			Meth.NoCheckMiddleTierRole();
			List<AllergyDef> listAllergyDefs=GetAll(includeHidden:false);
			if(allergyDefNum==0 || listAllergyDefs.Exists(x => x.AllergyDefNum==allergyDefNum)) {
				return listAllergyDefs;
			}
			AllergyDef allergyDef=GetOne(allergyDefNum);
			if(allergyDef!=null) {
				listAllergyDefs.Add(allergyDef);
			}
			return listAllergyDefs;
		}

		///<summary>Gets one AllergyDef from the db with matching description, returns null if not found.</summary>
		public static AllergyDef GetByDescription(string allergyDescription) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<AllergyDef>(MethodBase.GetCurrentMethod(),allergyDescription);
			}
			string command="SELECT * FROM allergydef WHERE Description='"+POut.String(allergyDescription)+"'";
			List<AllergyDef> retVal=Crud.AllergyDefCrud.SelectMany(command);
			if(retVal.Count>0) {
				return retVal[0];
			}
			return null;
		}

		///<summary>The definition with this name in any case, one that is not hidden first; null for none. For a definition made on the way (a received record, a form): alerts are kept
		///by definition, so a second one of the name would lose them.</summary>
		public static AllergyDef GetForName(string description) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<AllergyDef>(MethodBase.GetCurrentMethod(),description);
			}
			if(string.IsNullOrWhiteSpace(description)) {
				return null;
			}
			if(Api.ApiRouting.IsReadRouted(Api.ApiArea.Clinical)) {//READS-SETUP
				return ApiRows.List<AllergyDef>().Where(x => DatabaseText.IsSame(x.Description,description.Trim())).OrderBy(x => x.IsHidden).ThenBy(x => x.AllergyDefNum).FirstOrDefault();
			}
			string command="SELECT * FROM allergydef WHERE Description='"+POut.String(description.Trim())+"' ORDER BY IsHidden,AllergyDefNum";
			return Crud.AllergyDefCrud.SelectMany(command).FirstOrDefault();
		}

		///<summary>True for the form of a UNII: ten letters or digits.  Whether there is such a code is not known here.</summary>
		public static bool IsUnii(string uniiCode) {
			Meth.NoCheckMiddleTierRole();
			return uniiCode!=null && uniiCode.Length==10 && uniiCode.All(x => (x>='0' && x<='9') || (x>='A' && x<='Z') || (x>='a' && x<='z'));
		}

		///<summary>The definition with this UNII in any case; null for none, and for what is no UNII.  Of several the one of this name, else one that is not hidden, else the first one.</summary>
		public static AllergyDef GetByUnii(string uniiCode,string description) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<AllergyDef>(MethodBase.GetCurrentMethod(),uniiCode,description);
			}
			if(!IsUnii(uniiCode)) {
				return null;
			}
			if(Api.ApiRouting.IsReadRouted(Api.ApiArea.Clinical)) {//READS-CLINICAL
				return FindByUnii(ApiRows.List<AllergyDef>(),uniiCode,description);
			}
			string command="SELECT * FROM allergydef WHERE UniiCode='"+POut.String(uniiCode)+"' ORDER BY IsHidden,AllergyDefNum";
			return FindByUnii(Crud.AllergyDefCrud.SelectMany(command),uniiCode,description);
		}

		private static AllergyDef FindByUnii(List<AllergyDef> listAllergyDefs,string uniiCode,string description) {
			List<AllergyDef> listSame=!IsUnii(uniiCode) ? new List<AllergyDef>() : listAllergyDefs.Where(x => string.Equals((x.UniiCode??"").Trim(),uniiCode,StringComparison.OrdinalIgnoreCase))
				.OrderBy(x => x.IsHidden).ThenBy(x => x.AllergyDefNum).ToList();
			return listSame.Find(x => IsSameName(x.Description,description))??listSame.FirstOrDefault();
		}

		///<summary>The definition that an allergy of a received record goes on: that of its medication, else that of its UNII, else that of its name.  Null when one has to be made.</summary>
		public static AllergyDef GetForRecord(AllergyDef allergyDefNew) {
			Meth.NoCheckMiddleTierRole();
			return GetAllergyDefFromMedication(allergyDefNew.MedicationNum)//null without one
				??GetByUnii(allergyDefNew.UniiCode,allergyDefNew.Description)
				??GetForName(allergyDefNew.Description);
		}

		///<summary>The definition that an allergy of a received record is taken for by its UNII alone, although it has another name there: the user has to see both names, because a wrong UNII at a definition would
		///put the allergy down as another substance.  Null when it is found in another way, or not at all.  listAllergyDefsPatient: those of the patient's allergies.  listAllergyDefsBefore: the new ones that are
		///saved before this one.  listAllergyDefsAll: the practice's, the hidden ones too, which the window has: nothing is read for a row.</summary>
		public static AllergyDef GetOtherNameByUnii(AllergyDef allergyDefNew,List<AllergyDef> listAllergyDefsPatient,List<AllergyDef> listAllergyDefsBefore,List<AllergyDef> listAllergyDefsAll) {
			Meth.NoCheckMiddleTierRole();
			if(!IsUnii(allergyDefNew.UniiCode)) {
				return null;
			}
			//First what the patient has: it is not added again.
			if(listAllergyDefsPatient.Exists(x => IsSameMedicationOrName(x,allergyDefNew))) {
				return null;
			}
			AllergyDef allergyDef=listAllergyDefsPatient.Find(x => IsSameUnii(x,allergyDefNew));
			if(allergyDef!=null) {
				return allergyDef;
			}
			if(allergyDefNew.MedicationNum!=0 && listAllergyDefsAll.Exists(x => x.MedicationNum==allergyDefNew.MedicationNum)) {
				return null;
			}
			allergyDef=FindByUnii(listAllergyDefsAll,allergyDefNew.UniiCode,allergyDefNew.Description);
			if(allergyDef==null) {//One that is made with its UNII on the way, if none has its medication.
				if(listAllergyDefsBefore.Exists(x => IsSameMedicationOrName(x,allergyDefNew))) {
					return null;
				}
				allergyDef=listAllergyDefsBefore.Find(x => x.MedicationNum==0 && IsSameUnii(x,allergyDefNew) && !listAllergyDefsAll.Exists(y => !string.IsNullOrWhiteSpace(x.Description) && DatabaseText.IsSame(y.Description,x.Description.Trim())));
			}
			return allergyDef==null || IsSameName(allergyDef.Description,allergyDefNew.Description) ? null : allergyDef;
		}

		///<summary>By their medication, their UNII or their name, as GetForRecord finds the definition.</summary>
		public static bool IsSameAllergy(AllergyDef allergyDef,AllergyDef allergyDefNew) {
			Meth.NoCheckMiddleTierRole();
			return IsSameMedicationOrName(allergyDef,allergyDefNew) || IsSameUnii(allergyDef,allergyDefNew);
		}

		private static bool IsSameMedicationOrName(AllergyDef allergyDef,AllergyDef allergyDefNew) {
			return (allergyDefNew.MedicationNum!=0 && allergyDef.MedicationNum==allergyDefNew.MedicationNum) || IsSameName(allergyDef.Description,allergyDefNew.Description);
		}

		private static bool IsSameUnii(AllergyDef allergyDef,AllergyDef allergyDefNew) {
			return IsUnii(allergyDefNew.UniiCode) && string.Equals((allergyDef.UniiCode??"").Trim(),allergyDefNew.UniiCode,StringComparison.OrdinalIgnoreCase);
		}

		private static bool IsSameName(string description,string descriptionNew) {
			return string.Equals((description??"").Trim(),(descriptionNew??"").Trim(),StringComparison.OrdinalIgnoreCase);
		}

		///<summary>Used by API. Returns a single allergyDef with Description exactly matching the supplied string, or null if no match found. Matches without case sensitivity.</summary>
		public static AllergyDef GetByDescriptionForApi(string allergyDescription) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<AllergyDef>(MethodBase.GetCurrentMethod(),allergyDescription);
			}
			string command="SELECT * FROM allergydef WHERE Description LIKE '"+POut.String(allergyDescription)+"'";//matches regardless of case 
			return Crud.AllergyDefCrud.SelectOne(command);
		}

		///<summary></summary>
		public static long Insert(AllergyDef allergyDef){
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT){
				allergyDef.AllergyDefNum=Meth.GetLong(MethodBase.GetCurrentMethod(),allergyDef);
				return allergyDef.AllergyDefNum;
			}
			if(ClinicalCalls.IsRouted()) {//MA-ROUTE-CHART
				return ApiRows.Insert(allergyDef);
			}
			return Crud.AllergyDefCrud.Insert(allergyDef);
		}

		///<summary></summary>
		public static void Update(AllergyDef allergyDef){
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT){
				Meth.GetVoid(MethodBase.GetCurrentMethod(),allergyDef);
				return;
			}
			if(ClinicalCalls.IsRouted()) {//MA-ROUTE-CHART
				ApiRows.Update(allergyDef);
				return;
			}
			Crud.AllergyDefCrud.Update(allergyDef);
		}

		///<summary></summary>
		public static bool Update(AllergyDef allergyDef, AllergyDef allergyDefOld){
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT){
				return Meth.GetBool(MethodBase.GetCurrentMethod(),allergyDef,allergyDefOld);
			}
			if(ClinicalCalls.IsRouted()) {//MA-ROUTE-CHART
				return ApiRows.Update(allergyDef,allergyDefOld);
			}
			return Crud.AllergyDefCrud.Update(allergyDef,allergyDefOld);
		}

		///<summary></summary>
		public static List<AllergyDef> TableToList(DataTable table) {
			Meth.NoCheckMiddleTierRole();
			return Crud.AllergyDefCrud.TableToList(table);
		}

		///<summary></summary>
		public static void Delete(long allergyDefNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),allergyDefNum);
				return;
			}
			if(ClinicalCalls.IsRouted()) {//MA-ROUTE-CHART
				HealthSaves.DeleteRow<AllergyDef>(allergyDefNum);
				return;
			}
			string command= "DELETE FROM allergydef WHERE AllergyDefNum = "+POut.Long(allergyDefNum);
			Db.NonQ(command);
		}

		///<summary>Gets all AllergyDefs from db. This table isn't cached.</summary>
		public static List<AllergyDef> GetAll(bool includeHidden) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT){
				return Meth.GetObject<List<AllergyDef>>(MethodBase.GetCurrentMethod(),includeHidden);
			}
			if(Api.ApiRouting.IsReadRouted(Api.ApiArea.Clinical)) {//READS-SETUP
				return ApiRows.List<AllergyDef>().Where(x => includeHidden || !x.IsHidden).OrderBy(x => x.Description,DatabaseText.Comparer).ToList();
			}
			string command="";
			if(includeHidden) {
				command="SELECT * FROM allergydef ORDER BY Description";
			}
			else {
				command="SELECT * FROM allergydef WHERE IsHidden=0"
					+" ORDER BY Description";
			}
			return Crud.AllergyDefCrud.SelectMany(command);
		}

		///<summary>Returns true if the allergy def is in use and false if not.</summary>
		public static bool DefIsInUse(long allergyDefNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT){
				return Meth.GetBool(MethodBase.GetCurrentMethod(),allergyDefNum);
			}
			if(RecordUseReads.IsAskedByDelete(Api.ApiArea.Clinical)) {//READS-SETUP: deleteAllergyDef refuses
				return false;
			}
			string command="SELECT COUNT(*) FROM allergy WHERE AllergyDefNum="+POut.Long(allergyDefNum);
			if(Db.GetCount(command)!="0") {
				return true;
			}
			command="SELECT COUNT(*) FROM rxalert WHERE AllergyDefNum="+POut.Long(allergyDefNum);
			if(Db.GetCount(command)!="0") {
				return true;
			}
			if(allergyDefNum==PrefC.GetLong(PrefName.AllergiesIndicateNone)) {
				return true;
			}
			return false;
		}

		public static List<long> GetChangedSinceAllergyDefNums(DateTime dateTimeChangedSince) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<long>>(MethodBase.GetCurrentMethod(),dateTimeChangedSince);
			}
			string command="SELECT AllergyDefNum FROM allergydef WHERE DateTStamp > "+POut.DateT(dateTimeChangedSince);
			DataTable table=Db.GetTable(command);
			List<long> allergyDefNums = new List<long>(table.Rows.Count);
			for(int i=0;i<table.Rows.Count;i++) {
				allergyDefNums.Add(PIn.Long(table.Rows[i]["AllergyDefNum"].ToString()));
			}
			return allergyDefNums;
		}

		///<summary>The definitions with these keys, each once, by one question whatever their number: ask it before a loop, then Find or GetDescription in the list. None for a definition that is gone.</summary>
		public static List<AllergyDef> GetMultAllergyDefs(List<long> allergyDefNums) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<AllergyDef>>(MethodBase.GetCurrentMethod(),allergyDefNums);
			}
			allergyDefNums=allergyDefNums.Where(x => x>0).Distinct().ToList();
			if(allergyDefNums.Count>0 && Api.ApiRouting.IsReadRouted(Api.ApiArea.Clinical)) {//READS-SETUP: a small list, read whole
				return ApiRows.List<AllergyDef>().Where(x => allergyDefNums.Contains(x.AllergyDefNum)).OrderBy(x => x.AllergyDefNum).ToList();
			}
			string strAllergyDefNums="";
			DataTable table;
			if(allergyDefNums.Count>0) {
				for(int i=0;i<allergyDefNums.Count;i++) {
					if(i>0) {
						strAllergyDefNums+="OR ";
					}
					strAllergyDefNums+="AllergyDefNum='"+allergyDefNums[i].ToString()+"' ";
				}
				string command="SELECT * FROM allergydef WHERE "+strAllergyDefNums;
				table=Db.GetTable(command);
			}
			else {
				table=new DataTable();
			}
			List<AllergyDef> listAllergyDefs=Crud.AllergyDefCrud.TableToList(table);
			return listAllergyDefs;
		}

		///<summary>Gets all the AllergyDefs for the given patient, including those linked to an Allergy such that StatisIsActive!=0 if 
		///includeInactive==true.  If an Allergy linked to this patNum is linked to a missing AllergyDef, this missing AllergyDef is ignored.</summary>
		public static List<AllergyDef> GetAllergyDefs(long patNum,bool includeInactive) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<AllergyDef>>(MethodBase.GetCurrentMethod(),patNum,includeInactive);
			}
			if(ClinicalCalls.IsPlainReadOn()) {//PLAIN-READS: one for each of the patient's allergies, so that a kind can come twice
				if(patNum<=0) {
					return new List<AllergyDef>();
				}
				List<Allergy> listAllergies=ApiRows.List(new AllergyFilter { PatNum=patNum }).FindAll(x => includeInactive || x.StatusIsActive);
				Dictionary<long,AllergyDef> dictAllergyDefs=ApiRows.GetMany<AllergyDef>(listAllergies.Select(x => x.AllergyDefNum).Where(x => x>0).Distinct()).ToDictionary(x => x.AllergyDefNum);
				return listAllergies.FindAll(x => dictAllergyDefs.ContainsKey(x.AllergyDefNum)).OrderBy(x => x.AllergyNum).Select(x => dictAllergyDefs[x.AllergyDefNum].Copy()).ToList();
			}
			string command=@"SELECT allergydef.* FROM allergydef
				INNER JOIN allergy ON allergy.AllergyDefNum=allergydef.AllergyDefNum
				WHERE allergy.PatNum="+POut.Long(patNum)+" ";
			if(!includeInactive) {
				command+="AND allergy.StatusIsActive!=0";
			}
			return Crud.AllergyDefCrud.TableToList(Db.GetTable(command));
		}

		///<summary>Do not call from outside of ehr.  Returns the text for a SnomedAllergy Enum as it should appear in human readable form for a CCD.</summary>
		public static string GetSnomedAllergyDesc(SnomedAllergy snowmedAllergy) {
			string result;
			switch(snowmedAllergy){//TODO: hide snomed code from foreign users
				case SnomedAllergy.AdverseReactions:
					result="420134006 - Propensity to adverse reactions (disorder)";
					break;
				case SnomedAllergy.AdverseReactionsToDrug:
					result="419511003 - Propensity to adverse reactions to drug (disorder)";
					break;
				case SnomedAllergy.AdverseReactionsToFood:
					result="418471000 - Propensity to adverse reactions to food (disorder)";
					break;
				case SnomedAllergy.AdverseReactionsToSubstance:
					result="418038007 - Propensity to adverse reactions to substance (disorder)";
					break;
				case SnomedAllergy.AllergyToSubstance:
					result="419199007 - Allergy to substance (disorder)";
					break;
				case SnomedAllergy.DrugAllergy:
					result="416098002 - Drug allergy (disorder)";
					break;
				case SnomedAllergy.DrugIntolerance:
					result="59037007 - Drug intolerance (disorder)";
					break;
				case SnomedAllergy.FoodAllergy:
					result="414285001 - Food allergy (disorder)";
					break;
				case SnomedAllergy.FoodIntolerance:
					result="235719002 - Food intolerance (disorder)";
					break;
				case SnomedAllergy.None:
					result="";
					break;
				default:
					result="Error";
					break;
			}
			return result;
		}

		///<summary>Returns the name of the allergy. Returns an empty string if allergyDefNum=0 or if there is none with that number.</summary>
		public static string GetDescription(long allergyDefNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetString(MethodBase.GetCurrentMethod(),allergyDefNum);
			}
			if(allergyDefNum==0) {
				return "";
			}
			if(Api.ApiRouting.IsReadRouted(Api.ApiArea.Clinical)) {//READS-SETUP
				return ApiRows.Get<AllergyDef>(allergyDefNum)?.Description??"";
			}
			AllergyDef allergyDef=Crud.AllergyDefCrud.SelectOne(allergyDefNum);
			if(allergyDef==null) {
				return "";
			}
			return allergyDef.Description;
		}

		///<summary>The name out of a list that was read before (GetMultAllergyDefs), "" when the list doesn't have it. Asks nothing.</summary>
		public static string GetDescription(long allergyDefNum,List<AllergyDef> listAllergyDefs) {
			Meth.NoCheckMiddleTierRole();
			return listAllergyDefs.Find(x => x.AllergyDefNum==allergyDefNum)?.Description??"";
		}

		///<summary>Returns the AllergyDef with the corresponding SNOMED allergyTo code. Returns null if codeValue is empty string.</summary>
		public static AllergyDef GetAllergyDefFromCode(string codeValue) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<AllergyDef>(MethodBase.GetCurrentMethod(),codeValue);
			}
			if(codeValue=="") {
				return null;
			}
			string command="SELECT * FROM allergydef WHERE SnomedAllergyTo="+POut.String(codeValue);
			return Crud.AllergyDefCrud.SelectOne(command);
		}

		///<summary>Returns the AllergyDef with the corresponding Medication. Returns null if medicationNum is 0.</summary>
		public static AllergyDef GetAllergyDefFromMedication(long medicationNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<AllergyDef>(MethodBase.GetCurrentMethod(),medicationNum);
			}
			if(medicationNum==0) {
				return null;
			}
			if(Api.ApiRouting.IsReadRouted(Api.ApiArea.Clinical)) {//READS-SETUP
				return ApiRows.List(new AllergyDefFilter { MedicationNum=medicationNum }).FirstOrDefault();
			}
			string command="SELECT * FROM allergydef WHERE MedicationNum="+POut.Long(medicationNum);
			return Crud.AllergyDefCrud.SelectOne(command);
		}

		///<summary>Returns the AllergyDef set to SnomedType 2 (DrugAllergy) or SnomedType 3 (DrugIntolerance) that is attached to a medication with this rxnorm.  Returns null if rxnorm is 0 or no allergydef for this rxnorm exists.  Used by HL7 service for inserting drug allergies for patients.</summary>
		public static AllergyDef GetAllergyDefFromRxnorm(long rxCui) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<AllergyDef>(MethodBase.GetCurrentMethod(),rxCui);
			}
			if(rxCui==0) {
				return null;
			}
			string command="SELECT allergydef.* FROM allergydef "
				+"INNER JOIN medication ON allergydef.MedicationNum=medication.MedicationNum "
				+"AND medication.RxCui="+POut.Long(rxCui)+" "
				+"WHERE allergydef.SnomedType IN("+(int)SnomedAllergy.DrugAllergy+","+(int)SnomedAllergy.DrugIntolerance+") "
				+"ORDER BY allergydef.IsHidden,allergydef.AllergyDefNum";
			return Crud.AllergyDefCrud.SelectOne(command);
		}

		///<summary>Used to combine allergies. Starts with updating the FKs on any necessary tables, then removes the allergy from the allergydef table.</summary>
		public static void Combine(long allergyDefNumKeep,long allergyDefNumCombine) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),allergyDefNumKeep,allergyDefNumCombine);
				return;
			}
			if(ClinicalCalls.IsRouted()) {//MA-ROUTE-CHART
				HealthSaves.MergeAllergyDefs(allergyDefNumKeep,allergyDefNumCombine);
				return;
			}
			//Update FKs
			//allergy table
			string command="UPDATE allergy SET AllergyDefNum = "
				+POut.Long(allergyDefNumKeep)
				+" WHERE AllergyDefNum ="
				+POut.Long(allergyDefNumCombine);
			Db.NonQ(command);
			//reminderrule table
			command="UPDATE reminderrule SET CriterionFK = "
				+POut.Long(allergyDefNumKeep)
				+" WHERE ReminderCriterion = "+POut.Enum(EhrCriterion.Allergy)
				+" AND CriterionFK = "
				+POut.Long(allergyDefNumCombine);
			Db.NonQ(command);
			//rxalert table
			command="UPDATE rxalert SET AllergyDefNum = "
				+POut.Long(allergyDefNumKeep)
				+" WHERE AllergyDefNum = "
				+POut.Long(allergyDefNumCombine);
			Db.NonQ(command);
			//ehrtrigger table
			command="SELECT * FROM ehrtrigger WHERE LENGTH(AllergyDefNumList) > 0";
			List<EhrTrigger> listEhrTriggers=Crud.EhrTriggerCrud.SelectMany(command);
			for(int i=0;i<listEhrTriggers.Count;i++) {
				//AllergyDefNumList has each item wrapped in single spaced, resulting in the entire field having a leading and trailing space
				//as well as two spaces between each item.
				List<string> listAllergyDefNums
					=listEhrTriggers[i].AllergyDefNumList.Split(new string[] {" "},StringSplitOptions.RemoveEmptyEntries)
					.ToList();
				if(!listAllergyDefNums.Any(x => x==allergyDefNumCombine.ToString())) {//Kickout if defnum is not found in the list
					continue;
				}
				//Replace allergy defnum
				string allergyDefNumList="";
				for(int j=0;j<listAllergyDefNums.Count;j++) {
					if(listAllergyDefNums[j]==allergyDefNumCombine.ToString()) {
						listAllergyDefNums[j]=allergyDefNumKeep.ToString();
					}
					allergyDefNumList+=" "+listAllergyDefNums[j]+" ";//Add surrounding whitespace back
				}
				command="Update ehrtrigger SET AllergyDefNumList = "
					+"'"+POut.String(allergyDefNumList)+"'"
					+" WHERE EhrTriggerNum = "
					+POut.Long(listEhrTriggers[i].EhrTriggerNum);
				Db.NonQ(command);
			}
			//Delete allergydef
			command="Delete FROM allergydef WHERE AllergyDefNum ="
				+POut.Long(allergyDefNumCombine);
			Db.NonQ(command);
		}

		#region 26.1: Allergy Setup search and the missing-definition repair
		///<summary>The description of the allergy definition that the database maintenance check AllergyWithInvalidAllergyDef attaches orphaned
		///patient allergies to, after the UNKNOWN PROBLEM definition that DiseaseWithInvalidDiseaseDef uses.</summary>
		public const string DESCRIPTION_UNKNOWN="UNKNOWN ALLERGY";

		///<summary>Allergy Setup search: true when the description contains the search text, ignoring case and spaces around the search text.
		///Blank search text matches every definition.</summary>
		public static bool IsSearchMatch(AllergyDef allergyDef,string searchText) {
			Meth.NoCheckMiddleTierRole();
			if(allergyDef==null) {
				return false;
			}
			if(string.IsNullOrWhiteSpace(searchText)) {
				return true;
			}
			string description=allergyDef.Description??"";
			return CultureInfo.CurrentCulture.CompareInfo.IndexOf(description,searchText.Trim(),CompareOptions.IgnoreCase)>=0;
		}

		///<summary>The rows Allergy Setup shows: the definitions that match the search text (see IsSearchMatch), without hidden ones unless
		///includeHidden is true. Keeps the order of the list passed in and does not change that list.</summary>
		public static List<AllergyDef> FilterForSetup(List<AllergyDef> listAllergyDefs,string searchText,bool includeHidden) {
			Meth.NoCheckMiddleTierRole();
			if(listAllergyDefs==null) {
				return new List<AllergyDef>();
			}
			return listAllergyDefs.FindAll(x => x!=null && (includeHidden || !x.IsHidden) && IsSearchMatch(x,searchText));
		}

		///<summary>Returns the AllergyDefNum of the definition named UNKNOWN ALLERGY, preferring one that is not hidden. Inserts a new definition
		///with that name, not hidden, when there is none.</summary>
		public static long GetOrInsertUnknown() {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetLong(MethodBase.GetCurrentMethod());
			}
			string command="SELECT AllergyDefNum FROM allergydef WHERE Description='"+POut.String(DESCRIPTION_UNKNOWN)+"' "
				+"ORDER BY IsHidden,AllergyDefNum LIMIT 1";
			long allergyDefNum=PIn.Long(Db.GetScalar(command));
			if(allergyDefNum!=0) {
				return allergyDefNum;
			}
			ClinicalCalls.CheckDirect("AllergyDefs.GetOrInsertUnknown");
			AllergyDef allergyDef=new AllergyDef();
			allergyDef.Description=DESCRIPTION_UNKNOWN;
			allergyDef.IsHidden=false;
			allergyDef.SnomedType=SnomedAllergy.None;
			allergyDef.UniiCode="";
			return Crud.AllergyDefCrud.Insert(allergyDef);
		}
		#endregion 26.1: Allergy Setup search and the missing-definition repair
	}
}