using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;

namespace OpenPmsDentalBusiness{
	///<summary></summary>
	public class RequiredFieldConditions {
		#region CachePattern

		private class RequiredFieldConditionCache : CacheListAbs<RequiredFieldCondition> {
			protected override List<RequiredFieldCondition> GetCacheFromDb() {
				string command="SELECT * FROM requiredfieldcondition ORDER BY ConditionType,RequiredFieldConditionNum";
				return Crud.RequiredFieldConditionCrud.SelectMany(command);
			}
			protected override List<RequiredFieldCondition> TableToList(DataTable table) {
				return Crud.RequiredFieldConditionCrud.TableToList(table);
			}
			protected override RequiredFieldCondition Copy(RequiredFieldCondition requiredFieldCondition) {
				return requiredFieldCondition.Clone();
			}
			protected override DataTable ListToTable(List<RequiredFieldCondition> listRequiredFieldConditions) {
				return Crud.RequiredFieldConditionCrud.ListToTable(listRequiredFieldConditions,"RequiredFieldCondition");
			}
			protected override void FillCacheIfNeeded() {
				RequiredFieldConditions.GetTableFromCache(false);
			}
		}
		
		///<summary>The object that accesses the cache in a thread-safe manner.</summary>
		private static RequiredFieldConditionCache _requiredFieldConditionCache=new RequiredFieldConditionCache();

		public static List<RequiredFieldCondition> GetWhere(Predicate<RequiredFieldCondition> match,bool isShort=false) {
			return _requiredFieldConditionCache.GetWhere(match,isShort);
		}

		///<summary>Refreshes the cache and returns it as a DataTable. This will refresh the ClientWeb's cache and the ServerWeb's cache.</summary>
		public static DataTable RefreshCache() {
			return GetTableFromCache(true);
		}

		///<summary>Fills the local cache with the passed in DataTable.</summary>
		public static void FillCacheFromTable(DataTable table) {
			_requiredFieldConditionCache.FillCacheFromTable(table);
		}

		///<summary>Always refreshes the ClientWeb's cache.</summary>
		public static DataTable GetTableFromCache(bool doRefreshCache) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				DataTable table=Meth.GetTable(MethodBase.GetCurrentMethod(),doRefreshCache);
				_requiredFieldConditionCache.FillCacheFromTable(table);
				return table;
			}
			return _requiredFieldConditionCache.GetTableFromCache(doRefreshCache);
		}

		public static void ClearCache() {
			_requiredFieldConditionCache.ClearCache();
		}
		#endregion

		///<summary>Gets the requiredfieldconditions for one required field.</summary>
		public static List<RequiredFieldCondition> GetForRequiredField(long requiredFieldNum) {
			Meth.NoCheckMiddleTierRole();
			return GetWhere(x => x.RequiredFieldNum==requiredFieldNum);
		}

		///<summary></summary>
		public static long Insert(RequiredFieldCondition requiredFieldCondition){
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT){
				requiredFieldCondition.RequiredFieldConditionNum=Meth.GetLong(MethodBase.GetCurrentMethod(),requiredFieldCondition);
				return requiredFieldCondition.RequiredFieldConditionNum;
			}
			Api.SetupLists.SetupListCalls.CheckDirect("requiredfieldcondition");
			return Crud.RequiredFieldConditionCrud.Insert(requiredFieldCondition);
		}

		///<summary></summary>
		public static void Update(RequiredFieldCondition requiredFieldCondition){
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT){
				Meth.GetVoid(MethodBase.GetCurrentMethod(),requiredFieldCondition);
				return;
			}
			Api.SetupLists.SetupListCalls.CheckDirect("requiredfieldcondition");
			Crud.RequiredFieldConditionCrud.Update(requiredFieldCondition);
		}

		public static void DeleteAll(List<long> listRequiredFieldConditionNums) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),listRequiredFieldConditionNums);
				return;
			}
			if(listRequiredFieldConditionNums.Count<1) {
				return;
			}
			Api.SetupLists.SetupListCalls.CheckDirect("requiredfieldcondition");
			string command="DELETE FROM requiredfieldcondition WHERE RequiredFieldConditionNum IN("+string.Join(",",listRequiredFieldConditionNums)+")";
			Db.NonQ(command);
		}

		///<summary>Replaces the conditions of one type of a required field with the new ones.</summary>
		public static void Replace(List<long> listRequiredFieldConditionNumsOld,List<RequiredFieldCondition> listRequiredFieldConditionsNew) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),listRequiredFieldConditionNumsOld,listRequiredFieldConditionsNew);
				return;
			}
			DeleteAll(listRequiredFieldConditionNumsOld);
			for(int i=0;i<listRequiredFieldConditionsNew.Count;i++) {
				Insert(listRequiredFieldConditionsNew[i]);
			}
		}

		///<summary>The conditions of one type of a required field become listNew, all at once when Edit Required Field Condition is saved; an empty list deletes
		///them. listOld are the rows the window loaded, of the type it was opened for, which is another one when the user changed the type.</summary>
		public static void SetConditions(long requiredFieldNum,RequiredFieldName conditionType,List<RequiredFieldCondition> listNew,List<RequiredFieldCondition> listOld) {
			Meth.NoCheckMiddleTierRole();
			if(Api.ApiRouting.IsRouted(Api.ApiArea.SetupLists)) {
				List<RequiredFieldCondition> listOldOther=listOld.FindAll(x => x.ConditionType!=conditionType);
				Api.SetupLists.ApiSetupWholeLists.SetConditions(requiredFieldNum,conditionType,listNew,listOld.FindAll(x => x.ConditionType==conditionType),
					isAdded:listOldOther.Count>0);
				if(listOldOther.Count>0) {//Only once the new ones are saved: a refusal leaves the condition as it was.
					Api.SetupLists.ApiSetupWholeLists.SetConditions(requiredFieldNum,listOldOther[0].ConditionType,new List<RequiredFieldCondition>(),listOldOther);
				}
				return;
			}
			Replace(listOld.Select(x => x.RequiredFieldConditionNum).ToList(),listNew);
		}

		///<summary>The one or two conditions on an age (Birthdate) or a date (the other types) as Edit Required Field Condition shows them. The indexes
		///are its combo and list boxes': the operators >, &lt;, >=, &lt;= and And, Or; -1 for none. A blank second value makes one condition. problem is
		///what is wrong, or "": then nothing may be saved.</summary>
		public static List<RequiredFieldCondition> GetRangeConditions(long requiredFieldNum,RequiredFieldName conditionType,string value1,int idxOperator1,
			string value2,int idxOperator2,int idxRelationship,out string problem)
		{
			Meth.NoCheckMiddleTierRole();
			List<RequiredFieldCondition> listRequiredFieldConditions=new List<RequiredFieldCondition>();
			if(value1=="") {
				problem="Please enter a condition value.";
				return listRequiredFieldConditions;
			}
			problem=GetRangeProblem(conditionType,value1,idxOperator1);
			if(problem!="") {
				return listRequiredFieldConditions;
			}
			LogicalOperator logicalOperator=LogicalOperator.None;
			if(value2!="") {
				if(idxOperator2!=-1 && idxRelationship==-1) {
					problem="Please select 'And' or 'Or'.";
					return listRequiredFieldConditions;
				}
				problem=GetRangeProblem(conditionType,value2,idxOperator2);
				if(problem!="") {
					return listRequiredFieldConditions;
				}
				logicalOperator=idxRelationship==0 ? LogicalOperator.And : LogicalOperator.Or;
			}
			listRequiredFieldConditions.Add(new RequiredFieldCondition { RequiredFieldNum=requiredFieldNum,ConditionType=conditionType,ConditionValue=value1,
				Operator=(ConditionOperator)(idxOperator1+2),ConditionRelationship=logicalOperator });//Plus 2 because Equals and NotEquals are not in the combo box
			if(value2!="") {
				listRequiredFieldConditions.Add(new RequiredFieldCondition { RequiredFieldNum=requiredFieldNum,ConditionType=conditionType,ConditionValue=value2,
					Operator=(ConditionOperator)(idxOperator2+2),ConditionRelationship=logicalOperator });
			}
			return listRequiredFieldConditions;
		}

		private static string GetRangeProblem(RequiredFieldName conditionType,string value,int idxOperator) {
			Meth.NoCheckMiddleTierRole();
			if(idxOperator==-1) {
				return "Please select an operator from the drop down list.";
			}
			if(conditionType==RequiredFieldName.Birthdate) {
				return int.TryParse(value,out int _) ? "" : "Please enter a valid integer.";
			}
			return DateTime.TryParse(value,out DateTime _) ? "" : "Please enter a valid date.";
		}

		///<summary>Returns true if the conditions for StudentStatus are true.</summary>
		public static bool CheckStudentStatusConditions(int condCurIndex,List<RequiredFieldCondition> listRequiredFieldConditions,bool isNonStudent,bool isFullTimeStudent,bool isPartTimeStudent) {
			if(CultureInfo.CurrentCulture.Name.EndsWith("CA")) { //Canadian. en-CA or fr-CA
				return true;
			}
			if(listRequiredFieldConditions[condCurIndex].Operator==ConditionOperator.Equals) {
				if((isNonStudent && listRequiredFieldConditions[condCurIndex].ConditionValue=="Nonstudent")
					|| (isFullTimeStudent && listRequiredFieldConditions[condCurIndex].ConditionValue=="Fulltime")
					|| (isPartTimeStudent && listRequiredFieldConditions[condCurIndex].ConditionValue=="Parttime"))
				{
					return true;
				}
				return false;
			}
			//condCur.Operator==ConditionOperator.NotEquals
			List<RequiredFieldCondition> listRequiredFieldConditionsStudent=listRequiredFieldConditions.FindAll(x => x.ConditionType==RequiredFieldName.StudentStatus);
			if((isNonStudent && listRequiredFieldConditionsStudent.Any(x => x.ConditionValue=="Nonstudent"))
				|| (isFullTimeStudent && listRequiredFieldConditionsStudent.Any(x => x.ConditionValue=="Fulltime"))
				|| (isPartTimeStudent && listRequiredFieldConditionsStudent.Any(x => x.ConditionValue=="Parttime")))
			{
				return false;
			}
			return true;
		}

		///<summary>Checks to see if the Medicaid ID is the proper number of digits for the Medicaid State. If medicaid id is the proper number of digits, returns empty string. 
		///If medicaid id is NOT the proper number of digits, returns the proper number of digits as a string.</summary>
		public static string CheckMedicaidIDLength(string medicaidState,string medicaidID) {
			int reqLength=StateAbbrs.GetMedicaidIDLength(medicaidState);
			if(reqLength==0 || reqLength==medicaidID.Length) {
				return "";
			}
			return reqLength.ToString();
		}

		///<summary>Returns true if the conditions for MedicaidID/MedicaidState are true.</summary>
		public static bool CheckMedicaidConditions(string val,int condCurIndex,List<RequiredFieldCondition> listRequiredFieldConditions) {
			if(PrefC.GetBool(PrefName.EasyHideMedicaid)) {
				return true;
			}
			//The only possible value for ConditionValue is '' (an empty string)
			if((listRequiredFieldConditions[condCurIndex].Operator==ConditionOperator.Equals && val=="")
				|| (listRequiredFieldConditions[condCurIndex].Operator==ConditionOperator.NotEquals && val!="")) {
				return true;
			}
			return false;
		}

		///<summary>Returns true if the operator is Equals and the value is in the list of conditions or if the operator is NotEquals and the value is 
		///not in the list of conditions.</summary>
		public static bool ConditionComparerHelper(string val,int condCurIndex,List<RequiredFieldCondition> listRequiredFieldConditions) {
			RequiredFieldCondition requiredFieldCondition=listRequiredFieldConditions[condCurIndex];//Variable for convenience
			if(requiredFieldCondition.ConditionType==RequiredFieldName.Clinic && !PrefC.HasClinicsEnabled) {
				return true;
			}
			switch(requiredFieldCondition.Operator) {
				case ConditionOperator.Equals:
					return listRequiredFieldConditions.Any(x => x.ConditionType==requiredFieldCondition.ConditionType && x.ConditionValue==val);
				case ConditionOperator.NotEquals:
					return !listRequiredFieldConditions.Any(x => x.ConditionType==requiredFieldCondition.ConditionType && x.ConditionValue==val);
				default:
					return false;
			}
		}

		///<summary>Returns true if the conditions for this date condition are true. Handles pref checks as well.</summary>
		public static bool CheckDateConditions(string dateStr,int condCurIndex,List<RequiredFieldCondition> listRequiredFieldConditions) {
			RequiredFieldCondition requiredFieldCondition=listRequiredFieldConditions[condCurIndex];//Variable for convenience
			if(requiredFieldCondition.ConditionType==RequiredFieldName.AdmitDate && PrefC.GetBool(PrefName.EasyHideHospitals)) {
				return true;
			}
			if(requiredFieldCondition.ConditionType==RequiredFieldName.DischargeDate && PrefC.GetBool(PrefName.EasyHideHospitals)) {
				return true;
			}
			if(requiredFieldCondition.ConditionType==RequiredFieldName.DateTimeDeceased && !PrefC.GetBool(PrefName.ShowFeatureEhr)) {
				return true;
			}
			DateTime dateTime=DateTime.MinValue;
			if(dateStr=="" || !DateTime.TryParse(dateStr,out dateTime)) {
				return false;
			}
			List<RequiredFieldCondition> listRequiredFieldConditionDate=listRequiredFieldConditions.FindAll(x => x.ConditionType==requiredFieldCondition.ConditionType);
			if(listRequiredFieldConditionDate.Count<1) {
				return false;
			}
			//There should be no more than 2 conditions of a date type
			List<bool> listAreCondsMet=new List<bool>();
			for(int i=0;i<listRequiredFieldConditionDate.Count;i++) {
				listAreCondsMet.Add(CondOpComparer(dateTime,listRequiredFieldConditionDate[i].Operator,PIn.Date(listRequiredFieldConditionDate[i].ConditionValue)));
			}
			if(listAreCondsMet.Count<2 || listRequiredFieldConditionDate[1].ConditionRelationship==LogicalOperator.And) {
				return !listAreCondsMet.Contains(false);
			}
			return listAreCondsMet.Contains(true);
		}

		///<summary>Evaluates two dates using the provided operator.</summary>
		public static bool CondOpComparer(DateTime dateTime1,ConditionOperator conditionOperator,DateTime dateTime2) {
			return CondOpComparer(DateTime.Compare(dateTime1,dateTime2),conditionOperator,0);
		}

		///<summary>Evaluates two integers using the provided operator.</summary>
		public static bool CondOpComparer(int value1,ConditionOperator conditionOperator,int value2) {
			switch(conditionOperator) {
				case ConditionOperator.Equals:
					return value1==value2;
				case ConditionOperator.NotEquals:
					return value1!=value2;
				case ConditionOperator.GreaterThan:
					return value1>value2;
				case ConditionOperator.GreaterThanOrEqual:
					return value1>=value2;
				case ConditionOperator.LessThan:
					return value1<value2;
				case ConditionOperator.LessThanOrEqual:
					return value1<=value2;
			}
			return false;
		}

		/*
		///<summary></summary>
		public static void Delete(long requiredFieldConditionNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),requiredFieldConditionNum);
				return;
			}
			Crud.RequiredFieldConditionCrud.Delete(requiredFieldConditionNum);
		}

		///<summary></summary>
		public static List<RequiredFieldCondition> Refresh(long patNum){
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<RequiredFieldCondition>>(MethodBase.GetCurrentMethod(),patNum);
			}
			string command="SELECT * FROM requiredfieldcondition WHERE PatNum = "+POut.Long(patNum);
			return Crud.RequiredFieldConditionCrud.SelectMany(command);
		}

		///<summary>Gets one RequiredFieldCondition from the db.</summary>
		public static RequiredFieldCondition GetOne(long requiredFieldConditionNum){
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT){
				return Meth.GetObject<RequiredFieldCondition>(MethodBase.GetCurrentMethod(),requiredFieldConditionNum);
			}
			return Crud.RequiredFieldConditionCrud.SelectOne(requiredFieldConditionNum);
		}
		*/
	}
}