using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Reflection;
using CodeBase;
using OpenPmsDentalBusiness.Api.SecurityArea;
using OpenPmsDentalBusiness.Api.PatientsArea;
using System.Globalization;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.SetupLists;

namespace OpenPmsDentalBusiness{

	///<summary></summary>
	public class Providers {
		#region CachePattern
		private class ProviderCache : CacheListAbs<Provider> {
			protected override List<Provider> GetCacheFromDb() {
				string command="SELECT * FROM provider";
				if(PrefC.GetBool(PrefName.EasyHideDentalSchools)) {
					command+=" ORDER BY ItemOrder";
				}
				return Crud.ProviderCrud.SelectMany(command);
			}
			protected override List<Provider> TableToList(DataTable table) {
				return Crud.ProviderCrud.TableToList(table);
			}
			protected override List<Provider> PrepareRows(List<Provider> listRows) {
				return PrefC.GetBool(PrefName.EasyHideDentalSchools) ? listRows.OrderBy(x => x.ItemOrder).ThenBy(x => x.ProvNum).ToList() : listRows.OrderBy(x => x.ProvNum).ToList();
			}
			protected override Provider Copy(Provider provider) {
				return provider.Copy();
			}
			protected override DataTable ListToTable(List<Provider> listProviders) {
				return Crud.ProviderCrud.ListToTable(listProviders,"Provider");
			}
			protected override void FillCacheIfNeeded() {
				Providers.GetTableFromCache(false);
			}
			protected override bool IsInListShort(Provider provider) {
				return !provider.IsHidden && provider.ProvStatus!=ProviderStatus.Deleted;
			}
		}
		
		///<summary>The object that accesses the cache in a thread-safe manner.</summary>
		private static ProviderCache _providerCache=new ProviderCache();

		public static List<Provider> GetDeepCopy(bool isShort=false) {
			return _providerCache.GetDeepCopy(isShort);
		}

		///<summary>READS-SETUP: GetDeepCopy for whoever needs a provider's numbers (SSN and others), which the list in memory from the OpenPMS API is without: the same providers, each as the API has the row now.
		///A number that this user may not see is not known in it either. Throws ApiException.</summary>
		public static List<Provider> GetWhole(bool isShort=false) {
			Meth.NoCheckMiddleTierRole();
			List<Provider> listProviders=GetDeepCopy(isShort);
			if(!ApiLists.IsOn()) {
				return listProviders;
			}
			Dictionary<long,Provider> dictWhole=Api.Rows.ApiRows.List<Provider>().ToDictionary(x => x.ProvNum);
			return listProviders.ConvertAll(x => dictWhole.TryGetValue(x.ProvNum,out Provider providerWhole) ? providerWhole : x);
		}

		public static bool GetExists(Predicate<Provider> match,bool isShort=false) {
			return _providerCache.GetExists(match,isShort);
		}

		public static int GetFindIndex(Predicate<Provider> match,bool isShort=false) {
			return _providerCache.GetFindIndex(match,isShort);
		}

		public static Provider GetFirst(bool isShort=false) {
			return _providerCache.GetFirst(isShort);
		}

		public static Provider GetFirst(Func<Provider,bool> match,bool isShort=false) {
			return _providerCache.GetFirst(match,isShort);
		}

		public static Provider GetFirstOrDefault(Func<Provider,bool> match,bool isShort=false) {
			return _providerCache.GetFirstOrDefault(match,isShort);
		}

		public static Provider GetLastOrDefault(Func<Provider,bool> match,bool isShort=false) {
			return _providerCache.GetLastOrDefault(match,isShort);
		}

		public static List<Provider> GetWhere(Predicate<Provider> match,bool isShort=false) {
			return _providerCache.GetWhere(match,isShort);
		}

		///<summary>Refreshes the cache and returns it as a DataTable. This will refresh the ClientWeb's cache and the ServerWeb's cache.</summary>
		public static DataTable RefreshCache() {
			return GetTableFromCache(true);
		}

		///<summary>Fills the local cache with the passed in DataTable.</summary>
		public static void FillCacheFromTable(DataTable table) {
			_providerCache.FillCacheFromTable(table);
		}

		///<summary>Always refreshes the ClientWeb's cache.</summary>
		public static DataTable GetTableFromCache(bool doRefreshCache) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				DataTable table=Meth.GetTable(MethodBase.GetCurrentMethod(),doRefreshCache);
				_providerCache.FillCacheFromTable(table);
				return table;
			}
			return _providerCache.GetTableFromCache(doRefreshCache);
		}

		public static void ClearCache() {
			_providerCache.ClearCache();
		}
		#endregion

		#region Get Methods

		///<summary>Checks to see if the providers passed in have term dates that occur before the date passed in.
		///Returns a list of the ProvNums that have invalid term dates.  Otherwise; empty list.</summary>
		public static List<long> GetInvalidProvsByTermDate(List<long> listProvNums,DateTime dateCompare) {
			Meth.NoCheckMiddleTierRole();
			return GetWhere(x => listProvNums.Any(y => y==x.ProvNum) && x.DateTerm.Year > 1880 && x.DateTerm.Date < dateCompare.Date)
				.Select(x => x.ProvNum).ToList();
		}

		#endregion

		#region Misc Methods

		///<summary>Checks the appointment's provider and hygienist's term dates to see if an appointment should be scheduled or marked complete.
		///Returns an empty string if the appointment does not violate the Term Date for the provider or hygienist.
		///A non-empty return value should be displayed to the user in a message box (already translated).
		///isSetComplete simply modifies the message. Use this when checking if an appointment should be set complete.</summary>
		public static string CheckApptProvidersTermDates(Appointment apt,bool isSetComplete=false) {
			Meth.NoCheckMiddleTierRole();
			string message="";
			List<long> listProvNums=new List<long> { apt.ProvNum,apt.ProvHyg };
			List<long> listInvalidProvNums=Providers.GetInvalidProvsByTermDate(listProvNums,apt.AptDateTime);
			if(listInvalidProvNums.Count==0) {
				return message;
			}
			if(listInvalidProvNums.Contains(apt.ProvNum)) {
				message+="provider";
			}
			if(listInvalidProvNums.Contains(apt.ProvHyg)) {
				if(message!="") {
					message+=" and ";
				}
				message+="hygienist";
			}
			if(listInvalidProvNums.Contains(apt.ProvNum) && listInvalidProvNums.Contains(apt.ProvHyg)) {//used for grammar
				message="The "+message+" selected for this appointment have Term Dates prior to the selected day and time. "
					+"Please select another "+message+(isSetComplete ? " to set the appointment complete." : ".");
			}
			else {
				message="The "+message+" selected for this appointment has a Term Date prior to the selected day and time. "
					+"Please select another "+message+(isSetComplete ? " to set the appointment complete." : ".");
			}
			Lans.g("Providers",message);
			return message;
		}

		#endregion

		///<summary>Gets list of all providers from the database.  Returns an empty list if none are found.</summary>
		public static List<Provider> GetAll() {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<Provider>>(MethodBase.GetCurrentMethod());
			}
			return _providerCache.GetRowsNow().OrderBy(x => x.ProvNum).ToList();
		}

		///<summary></summary>
		public static void Update(Provider provider){
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT){
				Meth.GetVoid(MethodBase.GetCurrentMethod(),provider);
				return;
			}
			SecurityCalls.CheckDirect("Providers.Update");//MA-ROUTE-SECURITY: ProviderEdit
			Crud.ProviderCrud.Update(provider);
		}

		///<summary>Writes only what differs from providerOld, so what another computer changed meanwhile stays.</summary>
		public static bool Update(Provider provider,Provider providerOld) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetBool(MethodBase.GetCurrentMethod(),provider,providerOld);
			}
			SecurityCalls.CheckDirect("Providers.Update");//MA-ROUTE-SECURITY: ProviderSaves.SetColors
			return Crud.ProviderCrud.Update(provider,providerOld);
		}

		///<summary>The provider is no instructor any more: their user was given another provider or none.</summary>
		public static void ClearIsInstructor(long provNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),provNum);
				return;
			}
			SecurityCalls.CheckDirect("Providers.ClearIsInstructor");//MA-ROUTE-SECURITY: with the user (UserEdit)
			Db.NonQ("UPDATE provider SET IsInstructor=0 WHERE ProvNum="+POut.Long(provNum));
		}

		///<summary>Numbers the providers in the order of the list, writing only that number and only where it differs. Returns true if any did.</summary>
		public static bool UpdateItemOrders(List<long> listProvNums) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetBool(MethodBase.GetCurrentMethod(),listProvNums);
			}
			SecurityCalls.CheckDirect("Providers.UpdateItemOrders");//MA-ROUTE-SECURITY: ProviderSaves.Reorder
			bool hasChanged=false;
			DataTable table=Db.GetTable("SELECT ProvNum,ItemOrder FROM provider");
			for(int i=0;i<table.Rows.Count;i++) {
				long provNum=PIn.Long(table.Rows[i]["ProvNum"].ToString());
				int itemOrder=listProvNums.IndexOf(provNum);
				if(itemOrder<0 || itemOrder==PIn.Int(table.Rows[i]["ItemOrder"].ToString())) {
					continue;
				}
				Db.NonQ("UPDATE provider SET ItemOrder="+POut.Int(itemOrder)+" WHERE ProvNum="+POut.Long(provNum));
				hasChanged=true;
			}
			return hasChanged;
		}

		///<summary></summary>
		public static long Insert(Provider provider){
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT){
				provider.ProvNum=Meth.GetLong(MethodBase.GetCurrentMethod(),provider);
				return provider.ProvNum;
			}
			SecurityCalls.CheckDirect("Providers.Insert");//MA-ROUTE-SECURITY: ProviderEdit
			return Crud.ProviderCrud.Insert(provider);
		}

		/// <summary>This checks for the maximum number of provnum in the database and then returns the one directly after.  Not guaranteed to be a unique primary key.</summary>
		public static long GetNextAvailableProvNum() {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetLong(MethodBase.GetCurrentMethod());
			}
			return _providerCache.GetRowsNow().Select(x => x.ProvNum).DefaultIfEmpty(0).Max()+1;
		}

		///<summary>Increments all (privider.ItemOrder)s that are >= the ItemOrder of the provider passed in 
		///but does not change the item order of the provider passed in.</summary>
		public static void MoveDownBelow(Provider provider) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),provider);
				return;
			}
			SecurityCalls.CheckDirect("Providers.MoveDownBelow");//MA-ROUTE-SECURITY: with the new provider
			//Add 1 to all item orders equal to or greater than new provider's item order
			Db.NonQ("UPDATE provider SET ItemOrder=ItemOrder+1"
				+" WHERE ProvNum!="+provider.ProvNum
				+" AND ItemOrder>="+provider.ItemOrder);
		}

		///<summary>Only used from FormProvEdit if user clicks cancel before finishing entering a new provider.</summary>
		public static void Delete(Provider prov){
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),prov);
				return;
			}
			SecurityCalls.CheckDirect("Providers.Delete");//MA-ROUTE-SECURITY
			string command="DELETE from provider WHERE provnum = '"+prov.ProvNum.ToString()+"'";
 			Db.NonQ(command);
		}

		///<summary>READS-SETUP: the table of RefreshStandard and RefreshForDentalSchool out of the lists in memory, with the numbers of patients (all but Deleted and Deceased) from the OpenPMS API when they are
		///shown. A provider without patients has none, as in the statements.</summary>
		private static DataTable MakeSetupTable(IEnumerable<Provider> enumerableProviders,bool isPatCountShown,bool isSchool) {
			DataTable table=new DataTable();
			foreach(string column in new[] { "Abbr","LName","FName","UserName" }) {
				table.Columns.Add(column);
			}
			foreach(string column in new[] { "IsHidden","ItemOrder","ProvStatus","IsHiddenReport" }) {
				table.Columns.Add(column,typeof(int));
			}
			table.Columns.Add("ProvNum",typeof(long));
			if(isSchool) {
				table.Columns.Add("GradYear");
				table.Columns.Add("Descript");
				table.Columns.Add("IsInstructor",typeof(int));
			}
			table.Columns.Add("PatCountPri",typeof(int));
			table.Columns.Add("PatCountSec",typeof(int));
			Dictionary<string,Dictionary<long,int>> dictCounts=isPatCountShown ? PatientCounts.Get(new[] { PatientCounts.PriProv,PatientCounts.SecProv },PatientStatus.Deleted,PatientStatus.Deceased) : null;
			Dictionary<long,string> dictUserNames=Userods.GetRowsNow().Where(x => x.ProvNum!=0).GroupBy(x => x.ProvNum).ToDictionary(x => x.Key,x => x.Select(y => y.UserName).Max(DatabaseText.Comparer));
			Dictionary<long,SchoolClass> dictSchoolClasses=isSchool ? SchoolClasses.GetDeepCopy().ToDictionary(x => x.SchoolClassNum) : new Dictionary<long,SchoolClass>();
			foreach(Provider provider in enumerableProviders) {
				DataRow dataRow=table.NewRow();
				dataRow["Abbr"]=provider.Abbr;
				dataRow["LName"]=provider.LName;
				dataRow["FName"]=provider.FName;
				dataRow["UserName"]=dictUserNames.GetValueOrDefault(provider.ProvNum);
				dataRow["IsHidden"]=provider.IsHidden ? 1 : 0;
				dataRow["ItemOrder"]=provider.ItemOrder;
				dataRow["ProvStatus"]=(int)provider.ProvStatus;
				dataRow["IsHiddenReport"]=provider.IsHiddenReport ? 1 : 0;
				dataRow["ProvNum"]=provider.ProvNum;
				if(isSchool) {
					dataRow["IsInstructor"]=provider.IsInstructor ? 1 : 0;
					if(dictSchoolClasses.TryGetValue(provider.SchoolClassNum,out SchoolClass schoolClass)) {
						dataRow["GradYear"]=schoolClass.GradYear.ToString(CultureInfo.InvariantCulture);
						dataRow["Descript"]=schoolClass.Descript;
					}
				}
				if(dictCounts!=null) {
					dataRow["PatCountPri"]=dictCounts[PatientCounts.PriProv].TryGetValue(provider.ProvNum,out int countPri) ? countPri : (object)DBNull.Value;
					dataRow["PatCountSec"]=dictCounts[PatientCounts.SecProv].TryGetValue(provider.ProvNum,out int countSec) ? countSec : (object)DBNull.Value;
				}
				table.Rows.Add(dataRow);
			}
			return table;
		}

		///<summary>Gets table for the FormProviderSetup window.  Always orders by ItemOrder.</summary>
		public static DataTable RefreshStandard(bool canShowPatCount){
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetTable(MethodBase.GetCurrentMethod(),canShowPatCount);
			}
			if(Api.ApiRouting.IsReadRouted(Api.ApiArea.Security)) {//READS-SETUP
				return MakeSetupTable(_providerCache.GetRowsNow().OrderBy(x => x.ItemOrder).ThenBy(x => x.ProvNum),canShowPatCount,isSchool:false);
			}
			//Max function used because some providers may have multiple user names.
			string command="SELECT Abbr,LName,FName,provider.IsHidden,provider.ItemOrder,provider.ProvNum,MAX(UserName) UserName,ProvStatus,IsHiddenReport ";
			if(canShowPatCount) {
				command+=",PatCountPri,PatCountSec ";
			}
			command+="FROM provider "
			+"LEFT JOIN userod ON userod.ProvNum=provider.ProvNum ";//there can be multiple userods attached to one provider
			if(canShowPatCount) {
				command+="LEFT JOIN (SELECT PriProv, COUNT(*) PatCountPri FROM patient "
					+"WHERE patient.PatStatus!="+POut.Int((int)PatientStatus.Deleted)+" AND patient.PatStatus!="+POut.Int((int)PatientStatus.Deceased)+" "
					+"GROUP BY PriProv) patPri ON provider.ProvNum=patPri.PriProv  ";
				command+="LEFT JOIN (SELECT SecProv,COUNT(*) PatCountSec FROM patient "
					+"WHERE patient.PatStatus!="+POut.Int((int)PatientStatus.Deleted)+" AND patient.PatStatus!="+POut.Int((int)PatientStatus.Deceased)+" "
					+"GROUP BY SecProv) patSec ON provider.ProvNum=patSec.SecProv ";
			}
			command+="GROUP BY Abbr,LName,FName,provider.IsHidden,provider.ItemOrder,provider.ProvNum,ProvStatus,IsHiddenReport ";
			if(canShowPatCount) {
				command+=",PatCountPri,PatCountSec ";
			}
			command+="ORDER BY ItemOrder";
			return Db.GetTable(command);
		}

		///<summary>Gets table for main provider edit list when in dental school mode.  Always orders alphabetically, but there will be lots of filters to get the list shorter.  Must be very fast because refreshes while typing.  selectAll will trump selectInstructors and always return all providers.
		///isPatCountShown: only then are the patients counted when it is read through the OpenPMS API; the database's table always has the numbers.</summary>
		public static DataTable RefreshForDentalSchool(long schoolClassNum,string lastName,string firstName,string provNum,bool selectInstructors,bool selectAll,bool isPatCountShown=false) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetTable(MethodBase.GetCurrentMethod(),schoolClassNum,lastName,firstName,provNum,selectInstructors,selectAll,isPatCountShown);
			}
			if(Api.ApiRouting.IsReadRouted(Api.ApiArea.Security)) {//READS-SETUP
				return MakeSetupTable(_providerCache.GetRowsNow().Where(x => (schoolClassNum<=0 || x.SchoolClassNum==schoolClassNum) && DatabaseText.Contains(x.LName,lastName)
					&& DatabaseText.Contains(x.FName,firstName) && x.ProvNum.ToString(CultureInfo.InvariantCulture).Contains(provNum,StringComparison.Ordinal)
					&& (selectAll || (x.IsInstructor==selectInstructors && (selectInstructors || x.SchoolClassNum!=0))))
					.OrderBy(x => x.LName,DatabaseText.Comparer).ThenBy(x => x.FName,DatabaseText.Comparer).ThenBy(x => x.ProvNum),isPatCountShown,isSchool:true);
			}
			string command="SELECT Abbr,LName,FName,provider.IsHidden,provider.ItemOrder,provider.ProvNum,GradYear,IsInstructor,Descript,"
				+"MAX(UserName) UserName,"//Max function used for Oracle compatability (some providers may have multiple user names).
				+"PatCountPri,PatCountSec,ProvStatus,IsHiddenReport "
				+"FROM provider LEFT JOIN schoolclass ON provider.SchoolClassNum=schoolclass.SchoolClassNum "
				+"LEFT JOIN userod ON userod.ProvNum=provider.ProvNum "//there can be multiple userods attached to one provider
				+"LEFT JOIN (SELECT PriProv, COUNT(*) PatCountPri FROM patient "
					+"WHERE patient.PatStatus!="+POut.Int((int)PatientStatus.Deleted)+" AND patient.PatStatus!="+POut.Int((int)PatientStatus.Deceased)+" "
					+"GROUP BY PriProv) pat ON provider.ProvNum=pat.PriProv ";
			command+="LEFT JOIN (SELECT SecProv,COUNT(*) PatCountSec FROM patient "
				+"WHERE patient.PatStatus!="+POut.Int((int)PatientStatus.Deleted)+" AND patient.PatStatus!="+POut.Int((int)PatientStatus.Deceased)+" "
				+"GROUP BY SecProv) patSec ON provider.ProvNum=patSec.SecProv ";
			command+="WHERE TRUE ";//This is here so that we can prevent nested if-statements
			if(schoolClassNum>0) {
				command+="AND provider.SchoolClassNum="+POut.Long(schoolClassNum)+" ";
			}
			if(lastName!="") {
				command+="AND provider.LName LIKE '%"+POut.String(lastName)+"%' ";
			}
			if(firstName!="") {
				command+="AND provider.FName LIKE '%"+POut.String(firstName)+"%' ";
			}
			if(provNum!="") {
				command+="AND provider.ProvNum LIKE '%"+POut.String(provNum)+"%' ";
			}
			if(!selectAll) {
				command+="AND provider.IsInstructor="+POut.Bool(selectInstructors)+" ";
				if(!selectInstructors) {
					command+="AND provider.SchoolClassNum!=0 ";
				}
			}
			command+="GROUP BY Abbr,LName,FName,provider.IsHidden,provider.ItemOrder,provider.ProvNum,GradYear,IsInstructor,Descript,PatCountPri,PatCountSec "
				+"ORDER BY LName,FName";
			return Db.GetTable(command);
		}

		///<summary>Gets list of all instructors.  Returns an empty list if none are found.</summary>
		public static List<Provider> GetInstructors() {
			Meth.NoCheckMiddleTierRole();
			return GetWhere(x => x.IsInstructor);
		}

		public static List<Provider> GetChangedSince(DateTime changedSince) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<Provider>>(MethodBase.GetCurrentMethod(),changedSince);
			}
			string command="SELECT * FROM provider WHERE DateTStamp > "+POut.DateT(changedSince);
			//DataTable table=Db.GetTable(command);
			//return TableToList(table);
			return Crud.ProviderCrud.SelectMany(command);
		}

		///<summary>Gets all providers changed since a certain DateTime, returning a list of providers with the server's current DateTime. </summary>
		public static List<ProviderForApi> GetChangedSinceForApi(int limit,int offset,DateTime changedSince) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<ProviderForApi>>(MethodBase.GetCurrentMethod(),limit,offset,changedSince);
			}
			string command="SELECT * FROM provider WHERE DateTStamp >= "+POut.DateT(changedSince)+" ORDER BY provnum "
			+"LIMIT "+POut.Int(offset)+", "+POut.Int(limit);
			string commandDateTime="SELECT "+DbHelper.Now();
			DateTime dateTimeServer=PIn.DateT(OpenPmsDentalBusiness.Db.GetScalar(commandDateTime));//run before providers for rigorous inclusion of providers
			List<Provider> listProviders=Crud.ProviderCrud.TableToList(Db.GetTable(command));
			List<ProviderForApi> listProviderForApis=new List<ProviderForApi>();
			for(int i=0;i<listProviders.Count;i++) {
				ProviderForApi ProviderForApi=new ProviderForApi();
				ProviderForApi.ProviderCur=listProviders[i];
				ProviderForApi.DateTimeServer=dateTimeServer;
				listProviderForApis.Add(ProviderForApi);
			}
			return listProviderForApis;
		}

		///<summary></summary>
		public static string GetAbbr(long provNum, bool includeHidden=false) {
			Meth.NoCheckMiddleTierRole();
			Provider prov=_providerCache.GetFirstOrDefault(x => x.ProvNum==provNum);
			if(prov==null) {
				return "";
			}
			if(includeHidden){
				return prov.GetAbbr();
			}
			return prov.Abbr;//keeping old behavior, just in case
		}

	  ///<summary></summary>
		public static string GetLName(long provNum,List<Provider> listProvs=null) {
			Meth.NoCheckMiddleTierRole();
			Provider provider;
			if(listProvs==null) {//Use the cache.
				provider=GetLastOrDefault(x => x.ProvNum==provNum);
			}
			else {//Use the custom list passed in.
				provider=listProvs.LastOrDefault(x => x.ProvNum==provNum);
			}
			return (provider==null ? "" : provider.LName);
		}

		///<summary>First Last, Suffix</summary>
		public static string GetFormalName(long provNum) {
			Meth.NoCheckMiddleTierRole();
			Provider provider=GetLastOrDefault(x => x.ProvNum==provNum);
			string retStr="";
			if(provider!=null) {
				retStr=provider.FName+" "+provider.LName;
				if(provider.Suffix!="") {
					retStr+=", "+provider.Suffix;
				}
			}
			return retStr;
		}

		///<summary>Returns provider's preferred name.</summary>
		public static string GetPreferredName(long provNum) {
			Provider provider=GetLastOrDefault(x => x.ProvNum==provNum);
			string preferredName="";
			if(provider!=null) {
				preferredName=provider.PreferredName;
			}
			return preferredName;
		}
		
		///<summary>Abbr - LName, FName (hidden).  For dental schools -- ProvNum - LName, FName (hidden).</summary>
		public static string GetLongDesc(long provNum) {
			Meth.NoCheckMiddleTierRole();
			Provider provider=GetFirstOrDefault(x => x.ProvNum==provNum);
			return (provider==null ? "" : provider.GetLongDesc());
		}

		///<summary></summary>
		public static Color GetColor(long provNum) {
			Meth.NoCheckMiddleTierRole();
			Provider prov=_providerCache.GetFirstOrDefault(x => x.ProvNum==provNum);
			if(prov==null) {
				return Color.White;
			}
			if(prov.ProvColor.ToArgb()==Color.Transparent.ToArgb() || prov.ProvColor.ToArgb() == 0) {
				return Color.White;
			}
			return prov.ProvColor;
		}

		///<summary></summary>
		public static Color GetOutlineColor(long provNum) {
			Meth.NoCheckMiddleTierRole();
			Provider prov=_providerCache.GetFirstOrDefault(x => x.ProvNum==provNum);
			if(prov==null) {
				return Color.Black;
			}
			if(prov.OutlineColor.ToArgb()==Color.Transparent.ToArgb() || prov.OutlineColor.ToArgb() == 0) {
				return Color.Black;
			}
			return prov.OutlineColor;
		}

		///<summary></summary>
		public static bool GetIsSec(long provNum) {
			Meth.NoCheckMiddleTierRole();
			Provider prov=_providerCache.GetFirstOrDefault(x => x.ProvNum==provNum);
			if(prov==null) {
				return false;
			}
			return prov.IsSecondary;
		}

		///<summary>Gets a provider from Cache.  If provnum is not valid, then it returns null.</summary>
		public static Provider GetProv(long provNum) {
			Meth.NoCheckMiddleTierRole();
			return _providerCache.GetFirstOrDefault(x => x.ProvNum==provNum);
		}

		///<summary>Gets a provider from the DB. Returns null if not found. Required for API.</summary>
		public static Provider GetProvFromDb(long provNum) {
			if(provNum==0) {
				return null;
			}
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<Provider>(MethodBase.GetCurrentMethod(),provNum);
			} 
			return _providerCache.GetRowsNow().Find(x => x.ProvNum==provNum);
		}

		///<summary>Gets all providers that have the matching prov nums from ListLong.  Returns an empty list if no matches.</summary>
		public static List<Provider> GetProvsByProvNums(List<long> listProvNums,bool isShort=false) {
			Meth.NoCheckMiddleTierRole();
			return GetWhere(x => listProvNums.Contains(x.ProvNum),isShort);
		}

		///<summary>Gets a list of providers from ListLong.  If none found or if either LName or FName are an empty string, returns an empty list.  There may be more than on provider with the same FName and LName so we will return a list of all such providers.  Usually only one will exist with the FName and LName provided so list returned will have count 0 or 1 normally.  Name match is not case sensitive.</summary>
		public static List<Provider> GetProvsByFLName(string lName,string fName) {
			Meth.NoCheckMiddleTierRole();
			if(string.IsNullOrWhiteSpace(lName) || string.IsNullOrWhiteSpace(fName)) {
				return new List<Provider>();
			}
			//GetListLong already returns a copy of the prov from the cache, no need to .Copy
			return Providers.GetWhere(x => x.LName.ToLower()==lName.ToLower() && x.FName.ToLower()==fName.ToLower());
		}

		///<summary>Gets a list of providers from ListLong with either the NPI provided or a blank NPI and the Medicaid ID provided.
		///medicaidId can be blank.  If the npi param is blank, or there are no matching provs, returns an empty list.
		///Shouldn't be two separate functions or we would have to compare the results of the two lists.</summary>
		public static List<Provider> GetProvsByNpiOrMedicaidId(string npi,string medicaidId) {
			Meth.NoCheckMiddleTierRole();
			List<Provider> retval=new List<Provider>();
			if(npi=="") {
				return retval;
			}
			List<Provider> listProvs=Providers.GetDeepCopy();
			for(int i=0;i<listProvs.Count;i++) {
				//if the prov has a NPI set and it's a match, add this prov to the list
				if(listProvs[i].NationalProvID!="") {
					if(listProvs[i].NationalProvID.Trim().ToLower()==npi.Trim().ToLower()) {
						retval.Add(listProvs[i].Copy());
					}
				}
				else {//if the NPI is blank and the Medicaid ID is set and it's a match, add this prov to the list
					if(listProvs[i].MedicaidID!=""
						&& listProvs[i].MedicaidID.Trim().ToLower()==medicaidId.Trim().ToLower())
					{
						retval.Add(listProvs[i].Copy());
					}
				}
			}
			return retval;
		}

		///<summary>Gets all providers associated to users that have a clinic set to the clinic passed in.  Passing in 0 will get a list of providers not assigned to any clinic or to any users.</summary>
		public static List<Provider> GetProvsByClinic(long clinicNum) {
			Meth.NoCheckMiddleTierRole();
			List<Provider> listProvsWithClinics=new List<Provider>();
			List<Userod> listUsersShort=Userods.GetDeepCopy(true);
			for(int i=0;i<listUsersShort.Count;i++) {
				Provider prov=Providers.GetProv(listUsersShort[i].ProvNum);
				if(prov==null) {
					continue;
				}
				List<UserClinic> listUserClinics=UserClinics.GetForUser(listUsersShort[i].UserNum);
				//If filtering by a specific clinic, make sure the clinic matches the clinic passed in.
				//If the user is associated to multiple clinics we check to make sure one of them isn't the clinic in question.
				if(clinicNum > 0 && !listUserClinics.Exists(x => x.ClinicNum==clinicNum)) {
					continue;
				}
				if(listUsersShort[i].ClinicNum > 0) {//User is associated to a clinic, add the provider to the list of provs with clinics.
					listProvsWithClinics.Add(prov);
				}
			}
			if(clinicNum==0) {//Return the list of providers without clinics.
				//We need to find all providers not associated to a clinic (via userod) and also include all providers not even associated to a user.
				//Since listProvsWithClinics is comprised of all providers associated to a clinic, simply loop through the provider cache and remove providers present in listProvsWithClinics.
				List<Provider> listProvsUnassigned=Providers.GetDeepCopy(true);
				for(int i=listProvsUnassigned.Count-1;i>=0;i--) {
					for(int j=0;j<listProvsWithClinics.Count;j++) {
						if(listProvsWithClinics[j].ProvNum==listProvsUnassigned[i].ProvNum) {
							listProvsUnassigned.RemoveAt(i);
							break;
						}
					}
				}
				return listProvsUnassigned;
			}
			else {
				return listProvsWithClinics;
			}
		}

		///<summary>Gets all providers from the database.  Doesn't use the cache.</summary>
		public static List<Provider> GetProvsNoCache() {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<Provider>>(MethodBase.GetCurrentMethod());
			}
			string command="SELECT * FROM provider";
			return Crud.ProviderCrud.SelectMany(command);

		}

		///<summary>Gets a provider from the List.  If EcwID is not found, then it returns null.</summary>
		public static Provider GetProvByEcwID(string eID) {
			Meth.NoCheckMiddleTierRole();
			if(eID=="") {
				return null;
			}
			Provider provider=GetFirstOrDefault(x => x.EcwID==eID);
			if(provider!=null) {
				return provider;
			}
			//If using eCW, a provider might have been added from the business layer.
			//The UI layer won't know about the addition.
			//So we need to refresh if we can't initially find the prov.
			RefreshCache();
			return GetFirstOrDefault(x => x.EcwID==eID);
		}

		///<summary>Within the regular list of visible providers.  Will return -1 if the specified provider is not in the list.</summary>
		public static int GetIndex(long provNum) {
			Meth.NoCheckMiddleTierRole();
			return _providerCache.GetFindIndex(x => x.ProvNum==provNum,true);
		}

		public static List<Userod> GetAttachedUsers(long provNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<Userod>>(MethodBase.GetCurrentMethod(),provNum);
			}
			if(!_providerCache.GetRowsNow().Exists(x => x.ProvNum==provNum)) {
				return new List<Userod>();
			}
			return Userods.GetRowsNow().Where(x => x.ProvNum==provNum).OrderBy(x => x.UserNum).ToList();
		}

		///<summary>Returns the billing provnum to use based on practice/clinic settings.  Takes the treating provider provnum and clinicnum.
		///If clinics are enabled and clinicnum is passed in, the clinic's billing provider will be used.  Otherwise will use pactice defaults.
		///It will return a valid provNum unless the supplied treatProv was invalid.</summary>
		public static long GetBillingProvNum(long treatProv,long clinicNum) {
			Meth.NoCheckMiddleTierRole();
			if(clinicNum==0 || !PrefC.HasClinicsEnabled) {//If clinics are disabled don't use the clinic defaults, even if a clinicnum was passed in.
				if(PrefC.GetLong(PrefName.InsBillingProv)==0) {//default=0
					return PrefC.GetLong(PrefName.PracticeDefaultProv);
				}
				else if(PrefC.GetLong(PrefName.InsBillingProv)==-1) {//treat=-1
					return treatProv;
				}
				else {
					return PrefC.GetLong(PrefName.InsBillingProv);
				}
			}
			else{//Using clinics, and a clinic was pased in
				long clinicInsBillingProv=Clinics.GetClinic(clinicNum).InsBillingProv;
				if(clinicInsBillingProv==0) {//default=0
					return PrefC.GetLong(PrefName.PracticeDefaultProv);
				}
				else if(clinicInsBillingProv==-1) {//treat=-1
					return treatProv;
				}
				else {
					return clinicInsBillingProv;
				}
			}
		}

		/*
		///<summary>Used when adding a provider to get the next available itemOrder.</summary>
		public static int GetNextItemOrder(){
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetInt(MethodBase.GetCurrentMethod());
			}
			//Is this valid in Oracle??
			string command="SELECT MAX(ItemOrder) FROM provider";
			DataTable table=Db.GetTable(command);
			if(table.Rows.Count==0){
				return 0;
			}
			return PIn.Int(table.Rows[0][0].ToString())+1;
		}*/

		///<summary>Returns list of providers that are either not restricted to a clinic, or are restricted to the ClinicNum provided. Excludes hidden provs.  Passing ClinicNum=0 returns all unrestricted providers. Ordered by provider.ItemOrder.</summary>
		public static List<Provider> GetProvsForClinic(long clinicNum) {
			return GetProvsForClinicList(new List<long> { clinicNum });
		}

		///<summary>Returns list of providers that are either not restricted to a clinic, or are restricted to the list of ClinicNums provided. Excludes hidden provs.
		///Considers user restricted clinics. Passing a ClinicNum=0 returns all unrestricted providers. Ordered by provider.ItemOrder.</summary>
		public static List<Provider> GetProvsForClinicList(List<long> listClinicNums) {
			if(listClinicNums.IsNullOrEmpty()) {
				return new List<Provider>();
			}
			Meth.NoCheckMiddleTierRole();
			if(!PrefC.HasClinicsEnabled) {
				return Providers.GetDeepCopy(true);//if clinics not enabled, return all visible providers.
			}
			if(!Api.ApiLists.IsOn()) {//From the API a changed list comes by its event (ReferenceDataFollower), so a routed screen asks nothing beside its one call.
				ProviderClinicLinks.RefreshCache();
			}
			//Creates a dictionary of all UserNums specifically associated with a clinic and the list of each one's associated clinicNums 
			//The GetWhere uses a "UserClinicNum>-1" in its selection to behave as a "Where true" to retrieve everything from the cache 
			Dictionary<long,List<long>> dictUserClinicsReference=UserClinics.GetWhere(x => x.UserClinicNum>-1)
				.GroupBy(x => x.UserNum)
				.ToDictionary(x => x.Key,x => x.Select(y => y.ClinicNum)	//kvp (UserNumsAssociatedWithClinics, listAssociatedClinicNums)
				.ToList());
			//Creates a dictionary of all UserNums and list of either each one's associated clinics (if in above dictionary) or an empty list
			Dictionary<long,List<long>> dictUserClinics=Userods.GetDeepCopy()
				.ToDictionary(x => x.UserNum,x => dictUserClinicsReference.ContainsKey(x.UserNum)?dictUserClinicsReference[x.UserNum]:new List<long>());  //kvp (AllUserNums, listAssociatedClinicNumsIfAny)
			//Creates a dictionary of all ProvNums with each's list of associated UserNums (likely just one UserNum)
			Dictionary<long,List<long>> dictProvUsers=Userods.GetWhere(x => x.ProvNum>0)	//Where the user is a provider
				.GroupBy(x => x.ProvNum)
				.ToDictionary(x => x.Key,x => x.Select(y => y.UserNum)	//kvp (provNum, listAssociatedUserNums)
				.ToList());
			//List of providers restricted to clinics not in listClinicNums
			List<long> listProvsRestrictedOtherClinics=ProviderClinicLinks.GetProvsRestrictedToOtherClinics(listClinicNums);
			//Get providers that are not associated with any users OR a user not restricted to any clinic OR a provider associated to a user that is restricted to current clinic
			List<Provider> listProviders=Providers.GetWhere(x =>
				(!dictProvUsers.ContainsKey(x.ProvNum) //provider not associated to any users.
				|| dictProvUsers[x.ProvNum].Any(y=>dictUserClinics[y].Count==0) //provider associated with user not restricted to any clinics
				|| dictProvUsers[x.ProvNum].Any(y=>dictUserClinics[y].Any(z => listClinicNums.Contains(z)))),true); //provider associated to user restricted to clinic in listClinicNums
			//returns list of ProvNums from the above providers that are also not restricted to a clinic in listClinicNums
			return listProviders.Where(x => !listProvsRestrictedOtherClinics.Contains(x.ProvNum)).OrderBy(x => x.ItemOrder).ToList();
		}

		///<summary>Returns a list of providers that have a CareCreditMerchantId override. Can return null.</summary>
		public static List<Provider> GetProvsWithCareCreditOverrides(long clinicNum=-1) {
			Meth.NoCheckMiddleTierRole();
			List<long> listProvNumsWithOverrides=ProviderClinics.GetProvNumsWithCareCreditMerchantNums(clinicNum);
			if(listProvNumsWithOverrides.IsNullOrEmpty()) {
				return null;
			}
			return GetWhere(x => listProvNumsWithOverrides.Contains(x.ProvNum));
		}

		///<Summary>Used once in the Provider Select window to warn user of duplicate Abbrs.</Summary>
		public static string GetDuplicateAbbrs(){
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetString(MethodBase.GetCurrentMethod());
			}
			List<string> listDuplicates=_providerCache.GetRowsNow().Where(x => x.ProvStatus!=ProviderStatus.Deleted).OrderBy(x => x.ProvNum).GroupBy(x => x.Abbr).Where(x => x.Count()>1).Select(x => x.Key).ToList();
			return string.Join(",",listDuplicates);//returns empty string when listDuplicates is empty
		}

		///<summary>Returns the default practice provider. Returns null if there is no default practice provider set.</summary>
		public static Provider GetDefaultProvider() {
			Meth.NoCheckMiddleTierRole();
			return GetDefaultProvider(0);
		}

		///<summary>Returns the default provider for the clinic if it exists, else returns the default practice provider.  
		///Pass 0 to get practice default.  Can return null if no clinic or practice default provider found.</summary>
		public static Provider GetDefaultProvider(long clinicNum) {
			Meth.NoCheckMiddleTierRole();
			Clinic clinic=Clinics.GetClinic(clinicNum);
			Provider provider=null;
			if(clinic!=null && clinic.DefaultProv!=0) {//the clinic exists
				provider=Providers.GetProv(clinic.DefaultProv);
			}
			if(provider==null) {//If not using clinics or if the specified clinic does not have a valid default provider set.
				provider=Providers.GetProv(PrefC.GetLong(PrefName.PracticeDefaultProv));//Try to get the practice default.
			}
			return provider;
		}

		public static DataTable GetDefaultPracticeProvider(){
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetTable(MethodBase.GetCurrentMethod());
			}
			string command=@"SELECT FName,LName,Suffix,StateLicense
				FROM provider
        WHERE provnum="+PrefC.GetString(PrefName.PracticeDefaultProv);
			return Db.GetTable(command);
		}

		///<summary>We should merge these results with GetDefaultPracticeProvider(), but
		///that would require restructuring indexes in different places in the code and this is
		///faster to do as we are just moving the queries down in to the business layer for now.</summary>
		public static DataTable GetDefaultPracticeProvider2() {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetTable(MethodBase.GetCurrentMethod());
			}
			string command=@"SELECT FName,LName,Specialty "+
				"FROM provider WHERE provnum="+
				POut.Long(PrefC.GetLong(PrefName.PracticeDefaultProv));
				//Convert.ToInt32(((Pref)PrefC.HList["PracticeDefaultProv"]).ValueString);
			return Db.GetTable(command);
		}

		///<summary>We should merge these results with GetDefaultPracticeProvider(), but
		///that would require restructuring indexes in different places in the code and this is
		///faster to do as we are just moving the queries down in to the business layer for now.</summary>
		public static DataTable GetDefaultPracticeProvider3() {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetTable(MethodBase.GetCurrentMethod());
			}
			string command=@"SELECT NationalProvID "+
				"FROM provider WHERE provnum="+
				POut.Long(PrefC.GetLong(PrefName.PracticeDefaultProv));
			return Db.GetTable(command);
		}

		public static DataTable GetPrimaryProviders(long PatNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetTable(MethodBase.GetCurrentMethod(),PatNum);
			}
			string command=@"SELECT Fname,Lname from provider
                        WHERE provnum in (select priprov from 
                        patient where patnum = "+PatNum+")";
			return Db.GetTable(command);
		}

		///<summary>Returns the patient's last seen hygienist.  Returns null if no hygienist has been seen.</summary>
		public static Provider GetLastSeenHygienistForPat(long patNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<Provider>(MethodBase.GetCurrentMethod(),patNum);
			}
			//Look at all completed appointments and get the most recent secondary provider on it.
			string command=@"SELECT appointment.ProvHyg
				FROM appointment
				WHERE appointment.PatNum="+POut.Long(patNum)+@"
				AND appointment.ProvHyg!=0
				AND appointment.AptStatus="+POut.Int((int)ApptStatus.Complete)+@"
				ORDER BY AptDateTime DESC";
			List<long> listPatHygNums=Db.GetListLong(command);
			//Now that we have all hygienists for this patient.  Lets find the last non-hidden hygienist and return that one.
			List<Provider> listProviders=Providers.GetDeepCopy(true);
			List<long> listProvNums=listProviders.Select(x => x.ProvNum).Distinct().ToList();
			long lastHygNum=listPatHygNums.FirstOrDefault(x => listProvNums.Contains(x));
			return listProviders.FirstOrDefault(x => x.ProvNum==lastHygNum);
		}

		///<summary>Gets a list of providers based for the patient passed in based on the WebSchedProviderRule preference.</summary>
		public static List<Provider> GetProvidersForWebSched(long patNum,long clinicNum) {
			Meth.NoCheckMiddleTierRole();
			List<Provider> listProviders=Providers.GetDeepCopy(true);
			WebSchedProviderRules providerRule=PIn.Enum<WebSchedProviderRules>(
					ClinicPrefs.GetPref(PrefName.WebSchedProviderRule,clinicNum)?.ValueString??PrefC.GetString(PrefName.WebSchedProviderRule));
			switch(providerRule) {
				case WebSchedProviderRules.PrimaryProvider:
					Patient patPri=Patients.GetPat(patNum);
					Provider patPriProv=listProviders.Find(x => x.ProvNum==patPri.PriProv);
					if(patPriProv==null) {
						throw new Exception(Lans.g("Providers","Invalid primary provider set for patient."));
					}
					return new List<Provider>() { patPriProv };
				case WebSchedProviderRules.SecondaryProvider:
					Patient patSec=Patients.GetPat(patNum);
					Provider patSecProv=listProviders.Find(x => x.ProvNum==patSec.SecProv);
					if(patSecProv==null) {
						throw new Exception(Lans.g("Providers","No secondary provider set for patient."));
					}
					return new List<Provider>() { patSecProv };
				case WebSchedProviderRules.LastSeenHygienist:
					Provider lastHygProvider=GetLastSeenHygienistForPat(patNum);
					if(lastHygProvider==null) {
						throw new Exception(Lans.g("Providers","No last seen hygienist found for patient."));
					}
					return new List<Provider>() { lastHygProvider };
				case WebSchedProviderRules.FirstAvailable:
				default:
					return listProviders;
			}
		}

		///<summary>Gets a list of providers that are allowed to have new patient appointments scheduled for them.</summary>
		public static List<Provider> GetProvidersForWebSchedNewPatAppt(long clinicNum=0) {
			Meth.NoCheckMiddleTierRole();
			//Currently all providers are allowed to be considered for new patient appointments.
			//This follows the "WebSchedProviderRules.FirstAvailable" logic for recall Web Sched appointments which is what Nathan agreed upon.
			//This method is here so that we have a central location to go and get these types of providers in case we change this in the future.
			if(clinicNum==0) {
				return Providers.GetWhere(x => !x.IsNotPerson,true);//Make sure that we only return not is not persons.
			}
			else {
				return Providers.GetProvsForClinic(clinicNum).Where(x => !x.IsNotPerson).ToList();
			}
		}

		public static List<long> GetChangedSinceProvNums(DateTime changedSince) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<long>>(MethodBase.GetCurrentMethod(),changedSince);
			}
			string command="SELECT ProvNum FROM provider WHERE DateTStamp > "+POut.DateT(changedSince);
			DataTable dt=Db.GetTable(command);
			List<long> provnums = new List<long>(dt.Rows.Count);
			for(int i=0;i<dt.Rows.Count;i++) {
				provnums.Add(PIn.Long(dt.Rows[i]["ProvNum"].ToString()));
			}
			return provnums;
		}

		///<summary>Used along with GetChangedSinceProvNums</summary>
		public static List<Provider> GetMultProviders(List<long> provNums) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<Provider>>(MethodBase.GetCurrentMethod(),provNums);
			}
			if(provNums.Count==0) {
				return new List<Provider>();
			}
			return _providerCache.GetRowsNow().Where(x => provNums.Contains(x.ProvNum)).OrderBy(x => x.ProvNum).ToList();
		}

		/// <summary>Currently only used for Dental Schools and will only return Providers.ListShort if Dental Schools is not active.  Otherwise this will return a filtered provider list.</summary>
		public static List<Provider> GetFilteredProviderList(long provNum,string lName,string fName,long classNum) {
			Meth.NoCheckMiddleTierRole();
			List<Provider> listProvs=Providers.GetDeepCopy(true);
			if(PrefC.GetBool(PrefName.EasyHideDentalSchools)) {//This is here to save doing the logic below for users who have no way to filter the provider picker list.
				return listProvs;
			}
			for(int i=listProvs.Count-1;i>=0;i--) {
				if(provNum!=0 && !listProvs[i].ProvNum.ToString().Contains(provNum.ToString())) {
					listProvs.Remove(listProvs[i]);
					continue;
				}
				if(!String.IsNullOrWhiteSpace(lName) && !listProvs[i].LName.Contains(lName)) {
					listProvs.Remove(listProvs[i]);
					continue;
				}
				if(!String.IsNullOrWhiteSpace(fName) && !listProvs[i].FName.Contains(fName)) {
					listProvs.Remove(listProvs[i]);
					continue;
				}
				if(classNum!=0 && classNum!=listProvs[i].SchoolClassNum) {
					listProvs.Remove(listProvs[i]);
					continue;
				}
			}
			return listProvs;
		}

		///<summary>Returns a dictionary, with the key being ProvNum and the value being the production goal amount.</summary>
		public static decimal GetProductionGoalForProviders(List<long> listProvNums,List<long> listOpNums,DateTime start,DateTime end) {
			Meth.NoCheckMiddleTierRole();
			Dictionary<long,double> dictProvSchedHrs=Schedules.GetHoursSchedForProvsInRange(listProvNums,listOpNums,start,end);
			decimal amt=0;
			foreach(KeyValuePair<long,double> kvp in dictProvSchedHrs) {
				Provider prov=GetProv(kvp.Key);
				if(prov!=null) {
					amt+=(decimal)(kvp.Value*prov.HourlyProdGoalAmt);
				}
			}
			return amt;
		}

		///<summary>Removes a provider from the future schedule.  Currently called after a provider is hidden.</summary>
		public static void RemoveProvFromFutureSchedule(long provNum) {
			Meth.NoCheckMiddleTierRole();
			if(provNum<1) {//Invalid provNum, nothing to do.
				return;
			}
			List<long> provNums=new List<long>();
			provNums.Add(provNum);
			RemoveProvsFromFutureSchedule(provNums);
		}

		///<summary>Removes the providers from the future schedule.  Currently called from DBM to clean up hidden providers still on the schedule.</summary>
		public static void RemoveProvsFromFutureSchedule(List<long> provNums) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),provNums);
				return;
			}
			if(Api.AppointmentsArea.AppointmentCalls.IsRouted()) {//MA-ROUTE-APPT
				Api.AppointmentsArea.AppointmentSetupSaves.RemoveProvidersFromSchedule(provNums);
				return;
			}
			string provs="";
			for(int i=0;i<provNums.Count;i++) {
				if(provNums[i]<1) {//Invalid provNum, nothing to do.
					continue;
				}
				if(i>0) {
					provs+=",";
				}
				provs+=provNums[i].ToString();
			}
			if(provs=="") {//No valid provNums were passed in.  Simply return.
				return;
			}
			string command="SELECT ScheduleNum FROM schedule WHERE ProvNum IN ("+provs+") AND SchedDate > "+DbHelper.Now();
			DataTable table=Db.GetTable(command);
			List<string> listScheduleNums=new List<string>();//Used for deleting scheduleops below
			for(int i=0;i<table.Rows.Count;i++) {
				listScheduleNums.Add(table.Rows[i]["ScheduleNum"].ToString());
			}
			if(listScheduleNums.Count!=0) {
				command="DELETE FROM scheduleop WHERE ScheduleNum IN("+POut.String(String.Join(",",listScheduleNums))+")";
				Db.NonQ(command);
			}
			command="DELETE FROM schedule WHERE ProvNum IN ("+provs+") AND SchedDate > "+DbHelper.Now();
			Db.NonQ(command);
		}

		public static bool IsAttachedToUser(long provNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetBool(MethodBase.GetCurrentMethod(),provNum);
			}
			return GetAttachedUsers(provNum).Count>0;
		}

		///<summary>True when one of these providers has a user already.</summary>
		public static bool IsAnyAttachedToUser(List<long> listProvNums) {
			Meth.NoCheckMiddleTierRole();
			for(int i=0;i<listProvNums.Count;i++) {
				if(IsAttachedToUser(listProvNums[i])) {
					return true;
				}
			}
			return false;
		}

		///<summary>The provider picked in a list that starts with None: 0 for None, for nothing picked and for a position past the list.</summary>
		public static long GetProvNumAfterNone(List<Provider> listProviders,int selectedIndex) {
			Meth.NoCheckMiddleTierRole();
			if(selectedIndex<1 || selectedIndex>listProviders.Count) {
				return 0;
			}
			return listProviders[selectedIndex-1].ProvNum;
		}

		///<summary>Used to check if a specialty is in use when user is trying to hide it.</summary>
		public static bool IsSpecialtyInUse(long defNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetBool(MethodBase.GetCurrentMethod(),defNum);
			}
			return _providerCache.GetRowsNow().Exists(x => x.Specialty==defNum);
		}

		///<summary>Used to get a list of providers that are scheduled for today.  
		///Pass in specific clinicNum for providers scheduled in specific clinic, clinicNum of -1 for all clinics</summary>
		public static List<Provider> GetProvsScheduledToday(long clinicNum=-1) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<Provider>>(MethodBase.GetCurrentMethod(),clinicNum);
			}
			if(Api.ApiRouting.IsReadRouted(Api.ApiArea.Appointments)) {//READS-CLINICAL: of every clinic, as below, since a provider's schedule has no clinic
				return GetMultProviders(Api.Rows.ApiRows.List(new Api.Rows.ScheduleFilter { DateStart=DateTime.Today,DateEnd=DateTime.Today }).FindAll(x => x.SchedType==ScheduleType.Provider)
					.ConvertAll(x => x.ProvNum));
			}
			List<Schedule> listSchedulesForDate=Schedules.GetAllForDateAndType(DateTime.Today,ScheduleType.Provider);
			if(PrefC.HasClinicsEnabled && clinicNum>=0) {
				listSchedulesForDate.FindAll(x => x.ClinicNum==clinicNum);
			}
			List<long> listProvNums=listSchedulesForDate.Select(x => x.ProvNum).ToList();
			return Providers.GetMultProviders(listProvNums);
		}

		///<summary>Provider merge tool.  Returns the number of rows changed when the tool is used.</summary>
		public static long Merge(long provNumFrom, long provNumInto) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetLong(MethodBase.GetCurrentMethod(),provNumFrom,provNumInto);
			}
			if(Api.ProviderMergeApi.IsOn()) {//whole, with its log line and the rows it counted there
				Api.ProviderMergeApi.Merge(provNumFrom,provNumInto);
				return 0;
			}
			string[] provNumForeignKeys=new string[] { //add any new FKs to this list.
				"adjustment.ProvNum",
				"appointment.ProvNum",
				"appointment.ProvHyg",
				"apptviewitem.ProvNum",
				"claim.ProvTreat",
				"claim.ProvBill",
				//claim.ReferringProv is a referral, not a provider
				"claim.ProvOrderOverride",
				"claimproc.ProvNum",
				"clinic.DefaultProv",
				"clinic.InsBillingProv",
				"dispsupply.ProvNum",
				"ehrnotperformed.ProvNum",
				"emailmessage.ProvNumWebMail",
				"encounter.ProvNum",
				"equipment.ProvNumCheckedOut",
				"erxlog.ProvNum",
				"evaluation.InstructNum",
				"evaluation.StudentNum",
				"fee.ProvNum",
				"intervention.ProvNum",
        "labcase.ProvNum",
				"medicalorder.ProvNum",
				"medicationpat.ProvNum",
				"operatory.ProvDentist",
				"operatory.ProvHygienist",
				"orthocase.ProvNum",
				//"orthocharlog.ProvNum",
				"patient.PriProv",
				"patient.SecProv",
				"payplancharge.ProvNum",
        "paysplit.ProvNum",
				"perioexam.ProvNum",
				"proccodenote.ProvNum",
				"procedurecode.ProvNumDefault",
        "procedurelog.ProvNum",
				"procedurelog.ProvOrderOverride",
				"provider.ProvNumBillingOverride",
				//"providerclinic.ProvNum",
				"providerident.ProvNum",
				"refattach.ProvNum",
				"reqstudent.ProvNum",
				"reqstudent.InstructorNum",
				"rxpat.ProvNum",
				"schedule.ProvNum",
				"userod.ProvNum",
				"vaccinepat.ProvNumAdminister",
				"vaccinepat.ProvNumOrdering"
			};
			string command="";
			long retVal=0;
			//CLAIMS-MOVE-9 (G8): with the claims area served, the claim and claimproc columns through reassignClaimReferences (Provider).
			//CLAIMS-MOVE-12 (F2): first (the Provider kind reads none of the rows below), so a failure (ApplicationException in the API's words) stops
			//the merge with nothing written.
			bool isClaimsAreaServed=ClaimsOutsideRouted.IsServedNow();
			if(isClaimsAreaServed) {
				retVal+=ClaimsOutsideRouted.ReassignReferencesFirst(Api.ApiClaims.ReferenceKindProvider,provNumFrom,provNumInto);
			}
			for(int i=0;i<provNumForeignKeys.Length;i++) { //actually change all of the FKs in the above tables.
				string[] tableAndKeyName=provNumForeignKeys[i].Split(new char[] { '.' });
				if(isClaimsAreaServed && ClaimsMaintenanceRouted.IsAreaTable(tableAndKeyName[0])) {
					continue;
				}
				command="UPDATE "+tableAndKeyName[0]
					+" SET "+tableAndKeyName[1]+"="+POut.Long(provNumInto)
					+" WHERE "+tableAndKeyName[1]+"="+POut.Long(provNumFrom);
				retVal+=Db.NonQ(command);
			}
			//Merge any providerclinic rows associated to the FROM provider where the INTO provider does not have a row for said clinic.
			List<ProviderClinic> listProviderClinicsAll=ProviderClinics.GetByProvNums(new List<long>(){ provNumFrom,provNumInto});
			List<ProviderClinic> listProviderClinicsFrom=listProviderClinicsAll.FindAll(x => x.ProvNum==provNumFrom);
			List<ProviderClinic> listProviderClinicsInto=listProviderClinicsAll.FindAll(x => x.ProvNum==provNumInto);
			List<long> listProviderClinicNums=listProviderClinicsFrom.Where(x => !listProviderClinicsInto.Select(y => y.ClinicNum).Contains(x.ClinicNum))
				.Select(x => x.ProviderClinicNum)
				.ToList();
			if(!listProviderClinicNums.IsNullOrEmpty()) {
				command=$@"UPDATE providerclinic SET ProvNum = {POut.Long(provNumInto)}
					WHERE ProviderClinicNum IN({string.Join(",",listProviderClinicNums.Select(x => POut.Long(x)))})";
				Db.NonQ(command);
			}
			command="UPDATE provider SET IsHidden=1 WHERE ProvNum="+POut.Long(provNumFrom);
			Db.NonQ(command);
			command="UPDATE provider SET ProvStatus="+POut.Int((int)ProviderStatus.Deleted)+" WHERE ProvNum="+POut.Long(provNumFrom);
			Db.NonQ(command);
			return retVal;
		}

		///<summary>For the question before two providers are merged: CountPats and CountClaims, in one call when they are read through the OpenPMS API.</summary>
		public static (long countPats,long countClaims) CountUses(long provNum) {
			Meth.NoCheckMiddleTierRole();
			if(Api.ApiRouting.IsReadRouted(Api.ApiArea.Security)) {//READS-SETUP
				CountProviderUsesResponse countProviderUsesResponse=SetupListCalls.SendOfRecord<CountProviderUsesResponse>(new ApiCall(ApiOperations.CountProviderUses) { PathValues=SetupListCalls.Path("ProvNum",provNum) },"provider");
				return (countProviderUsesResponse.CountPatients,countProviderUsesResponse.CountClaims);
			}
			return (CountPats(provNum),CountClaims(provNum));
		}

		public static long CountPats(long provNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetLong(MethodBase.GetCurrentMethod(),provNum);
			}
			string command="SELECT COUNT(DISTINCT patient.PatNum) FROM patient WHERE (patient.PriProv="+POut.Long(provNum)
				+" OR patient.SecProv="+POut.Long(provNum)+")"
				+" AND patient.PatStatus=0";
			string retVal=Db.GetScalar(command);
			return PIn.Long(retVal);
		}

		public static long CountClaims(long provNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetLong(MethodBase.GetCurrentMethod(),provNum);
			}
			string command="SELECT COUNT(DISTINCT claim.ClaimNum) FROM claim WHERE claim.ProvBill="+POut.Long(provNum)
				+" OR claim.ProvTreat="+POut.Long(provNum);
			string retVal=Db.GetScalar(command);
			return PIn.Long(retVal);
		}

		///<summary>Gets the 0 provider for reports that display payments.</summary>
		public static Provider GetUnearnedProv() {
			return new Provider() {
				ProvNum=0,
				Abbr=Lans.g("Providers","No Provider")
			};
		}

		///<summary>Only for reports. Includes all providers where IsHiddenReport = 0 and ProvStatus != Deleted.</summary>
		public static List<Provider> GetListReports() {
			Meth.NoCheckMiddleTierRole();
			return GetWhere(x => !x.IsHiddenReport && x.ProvStatus!=ProviderStatus.Deleted);
		}

		///<summary>Only for reports. Includes all providers for a clinic where IsHiddenReport = 0 and ProvStatus != Deleted.</summary>
		public static List<Provider> GetListProvidersForClinic(long clinicNum) {
			Meth.NoCheckMiddleTierRole();
			return GetProvsForClinic(clinicNum).Where(x => !x.IsHiddenReport && x.ProvStatus!=ProviderStatus.Deleted).ToList();
		}
	}

	public class ProviderForApi {
		public Provider ProviderCur;
		public DateTime DateTimeServer;
	}

}










