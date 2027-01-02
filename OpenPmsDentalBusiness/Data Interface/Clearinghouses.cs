using System;
using System.Collections;
using System.Collections.Generic;
using System.Data;
using System.Reflection;
using System.Linq;
using System.IO;
using System.Globalization;
using CodeBase;
using System.Diagnostics;
using OpenPmsDentalBusiness.Eclaims;
using System.Threading;
using System.Text;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.InsuranceSetup;

namespace OpenPmsDentalBusiness {
	///<summary></summary>
	public class Clearinghouses {
		#region Cache Pattern

		private class ClearinghouseCache: CacheListAbs<Clearinghouse> {
			protected override List<Clearinghouse> GetCacheFromDb() {
				string command="SELECT * FROM clearinghouse WHERE ClinicNum=0 ORDER BY Description";
				List<Clearinghouse> listClearinghouses=Crud.ClearinghouseCrud.SelectMany(command);
				listClearinghouses.ForEach(x => x.Password=GetRevealPassword(x.Password));
				return listClearinghouses;
			}
			protected override List<Clearinghouse> TableToList(DataTable table) {
				return Crud.ClearinghouseCrud.TableToList(table);
			}
			protected override Clearinghouse Copy(Clearinghouse clearinghouse) {
				return clearinghouse.Copy();
			}
			protected override DataTable ListToTable(List<Clearinghouse> listClearinghouses) {
				return Crud.ClearinghouseCrud.ListToTable(listClearinghouses,"Clearinghouse");
			}
			protected override void FillCacheIfNeeded() {
				Clearinghouses.GetTableFromCache(false);
			}
			protected override bool IsInListShort(Clearinghouse clearinghouse) {
				return clearinghouse.CommBridge!=EclaimsCommBridge.MercuryDE;
			}
		}
		
		///<summary>The object that accesses the cache in a thread-safe manner.  The clearinghouse cache will only include HQ level houses.</summary>
		private static ClearinghouseCache _clearinghouseCache=new ClearinghouseCache();

		public static List<Clearinghouse> GetDeepCopy(bool isShort=false) {
			return _clearinghouseCache.GetDeepCopy(isShort);
		}

		public static List<Clearinghouse> GetWhere(Predicate<Clearinghouse> match,bool isShort=false) {
			return _clearinghouseCache.GetWhere(match,isShort);
		}

		public static Clearinghouse GetFirstOrDefault(Func<Clearinghouse,bool> match,bool isShort=false) {
			return _clearinghouseCache.GetFirstOrDefault(match,isShort);
		}

		///<summary>Refreshes the cache and returns it as a DataTable. This will refresh the ClientWeb's cache and the ServerWeb's cache.</summary>
		public static DataTable RefreshCache() {
			return GetTableFromCache(true);
		}

		///<summary>Fills the local cache with the passed in DataTable.</summary>
		public static void FillCacheFromTable(DataTable table) {
			_clearinghouseCache.FillCacheFromTable(table);
		}

		///<summary>Always refreshes the ClientWeb's cache.</summary>
		public static DataTable GetTableFromCache(bool doRefreshCache) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				DataTable table=Meth.GetTable(MethodBase.GetCurrentMethod(),doRefreshCache);
				_clearinghouseCache.FillCacheFromTable(table);
				return table;
			}
			return _clearinghouseCache.GetTableFromCache(doRefreshCache);
		}

		public static void ClearCache() {
			_clearinghouseCache.ClearCache();
		}
		#endregion

		#region Get Methods

		///<summary>Gets all clearinghouses for the specified clinic.  Returns an empty list if clinicNum=0.  
		///Use the cache if you want all HQ Clearinghouses.  Through the OpenPMS API (READS-SETUP) only what the list of clearinghouses shows: whose the rows are, and ExportPath.</summary>
		public static List<Clearinghouse> GetAllNonHq() {
			if(ApiRouting.IsReadRouted(ApiArea.InsuranceSetup)) {
				return ClearinghouseCalls.GetClinicRows();
			}
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<Clearinghouse>>(MethodBase.GetCurrentMethod());
			}
			string command="SELECT * FROM clearinghouse WHERE ClinicNum!=0 ORDER BY Description";
			List<Clearinghouse> listClearinghouses=Crud.ClearinghouseCrud.SelectMany(command);
			for(int i=0;i<listClearinghouses.Count;i++){ 
				listClearinghouses[i].Password=GetRevealPassword(listClearinghouses[i].Password);
			}
			return listClearinghouses;
		}

		///<summary>Returns the HQ-level default clearinghouse.  You must manually override using OverrideFields if needed.  If no default present, returns null.</summary>
		public static Clearinghouse GetDefaultEligibility() {
			Meth.NoCheckMiddleTierRole();
			return GetClearinghouse(PrefC.GetLong(PrefName.ClearinghouseDefaultEligibility));
		}

		///<summary>Gets the last batch number from db for the HQ version of this clearinghouseClin and increments it by one.
		///Then saves the new value to db and returns it.  So even if the new value is not used for some reason, it will have already been incremented.
		///Remember that LastBatchNumber is never accurate with local data in memory.</summary>
		public static int GetNextBatchNumber(Clearinghouse clearinghouse){
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetInt(MethodBase.GetCurrentMethod(),clearinghouse);
			}
			//get last batch number
			string command="SELECT LastBatchNumber FROM clearinghouse "
				+"WHERE ClearinghouseNum = "+POut.Long(clearinghouse.HqClearinghouseNum);
			DataTable table=Db.GetTable(command);
			int batchNum=PIn.Int(table.Rows[0][0].ToString());
			//and increment it by one
			if(clearinghouse.Eformat==ElectronicClaimFormat.Canadian){
				if(batchNum==999999){
					batchNum=1;
				}
				else{
					batchNum++;
				}
			}
			else{
				if(batchNum==999){
					batchNum=1;
				}
				else{
					batchNum++;
				}
			}
			//save the new batch number. Even if user cancels, it will have incremented.
			command="UPDATE clearinghouse SET LastBatchNumber="+batchNum.ToString()
				+" WHERE ClearinghouseNum = "+POut.Long(clearinghouse.HqClearinghouseNum);
			Db.NonQ(command);
			return batchNum;
		}

		///<summary>Returns the clearinghouseNum for claims for the supplied payorID.  If the payorID was not entered or if no default was set, then 0 is returned.</summary>
		public static long AutomateClearinghouseHqSelection(string payorID,EnumClaimMedType enumClaimMedType){
			Meth.NoCheckMiddleTierRole();
			//payorID can be blank.  For example, Renaissance does not require payorID.
			Clearinghouse clearinghouseHq=null;
			if(enumClaimMedType==EnumClaimMedType.Dental){
				if(PrefC.GetLong(PrefName.ClearinghouseDefaultDent)==0){
					return 0;
				}
				clearinghouseHq=GetClearinghouse(PrefC.GetLong(PrefName.ClearinghouseDefaultDent));
			}
			if(enumClaimMedType==EnumClaimMedType.Medical || enumClaimMedType==EnumClaimMedType.Institutional){
				if(PrefC.GetLong(PrefName.ClearinghouseDefaultMed)==0){
					//No default set, substituting emdeon medical otherwise first medical clearinghouse.
					List<Clearinghouse> listClearingHouses=GetDeepCopy(false);
					clearinghouseHq=listClearingHouses.Find(x => x.CommBridge==EclaimsCommBridge.EmdeonMedical&&x.HqClearinghouseNum==x.ClearinghouseNum);
					if(clearinghouseHq==null) {
						clearinghouseHq=listClearingHouses.Find(x => x.Eformat==ElectronicClaimFormat.x837_5010_med_inst&&x.HqClearinghouseNum==x.ClearinghouseNum);
					}
					//If we can't find a clearinghouse at all, just return 0.
					if(clearinghouseHq==null) {
						return 0;
					}
					return clearinghouseHq.ClearinghouseNum;
				}
				clearinghouseHq=GetClearinghouse(PrefC.GetLong(PrefName.ClearinghouseDefaultMed));
			}
			if(clearinghouseHq==null){//we couldn't find a default clearinghouse for that medType.  Needs to always be a default.
				return 0;
			}
			Clearinghouse clearinghouseOverride=GetClearinghouseByPayorID(payorID);
			if(clearinghouseOverride==null){ //no override, so just return the default.
				return clearinghouseHq.ClearinghouseNum;
			}
			if(clearinghouseOverride.Eformat==ElectronicClaimFormat.x837D_4010 
				|| clearinghouseOverride.Eformat==ElectronicClaimFormat.x837D_5010_dental
				|| clearinghouseOverride.Eformat==ElectronicClaimFormat.Canadian 
				|| clearinghouseOverride.Eformat==ElectronicClaimFormat.Ramq)
			{//all dental formats
				if(enumClaimMedType==EnumClaimMedType.Dental){//med type matches
					return clearinghouseOverride.ClearinghouseNum;
				}
			}
			if(clearinghouseOverride.Eformat!=ElectronicClaimFormat.x837_5010_med_inst){
				return clearinghouseHq.ClearinghouseNum;
			}
			if(enumClaimMedType==EnumClaimMedType.Medical || enumClaimMedType==EnumClaimMedType.Institutional) {//med type matches
				return clearinghouseOverride.ClearinghouseNum;
			}
			return clearinghouseHq.ClearinghouseNum;
		}

		///<summary>Returns the first clearinghouse that is associated to the corresponding payorID passed in.  Returns null if no match found.</summary>
		private static Clearinghouse GetClearinghouseByPayorID(string payorID) {
			Meth.NoCheckMiddleTierRole();
			if(string.IsNullOrEmpty(payorID)) {
				return null;
			}
			List<Clearinghouse> listClearinghouses=GetDeepCopy();
			for(int i = 0;i<listClearinghouses.Count;i++) {
				List<string> listPayorIDs=listClearinghouses[i].Payors.Split(',').ToList();
				if(listPayorIDs.Contains(payorID)) {
					return listClearinghouses[i];
				}
			}
			return null;
		}

		///<summary>Returns the HQ-level default clearinghouse.  You must manually override using OverrideFields if needed.  If no default present, returns null.</summary>
		public static Clearinghouse GetDefaultDental(){
			Meth.NoCheckMiddleTierRole();
			return GetClearinghouse(PrefC.GetLong(PrefName.ClearinghouseDefaultDent));
		}

		///<summary>Gets an HQ clearinghouse from cache.  Will return null if invalid.</summary>
		public static Clearinghouse GetClearinghouse(long clearinghouseNum){
			Meth.NoCheckMiddleTierRole();
			Clearinghouse clearinghouse=GetFirstOrDefault(x => x.ClearinghouseNum==clearinghouseNum);
			return clearinghouse;
		}

		///<summary>Gets revealed password for a clearinghouse password.</summary>
		public static string GetRevealPassword(string concealPassword) {
			Meth.NoCheckMiddleTierRole();
			string revealedPassword="";
			Secrets.RevealClearinghouse(concealPassword,out revealedPassword);
			return revealedPassword;
		}

		///<summary>Returns the clinic-level clearinghouse for the passed in Clearinghouse.  Usually used in conjunction with ReplaceFields().
		///Can return null.</summary>
		public static Clearinghouse GetForClinic(Clearinghouse clearinghouseHq,long clinicNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<Clearinghouse>(MethodBase.GetCurrentMethod(),clearinghouseHq,clinicNum);
			}
			if(clinicNum==0) { //HQ
				return null;
			}
			if(Api.InsuranceSetup.ClearinghouseCalls.IsReadOn()) {//READS-SETUP: without the sign-in and what only a send needs
				return Api.InsuranceSetup.ClearinghouseCalls.GetClinicRow(clearinghouseHq.ClearinghouseNum,clinicNum);
			}
			string command="SELECT * FROM clearinghouse WHERE HqClearinghouseNum="+clearinghouseHq.ClearinghouseNum+" AND ClinicNum="+POut.Long(clinicNum);
			Clearinghouse clearinghouseRetVal=Crud.ClearinghouseCrud.SelectOne(command);
			if(clearinghouseRetVal==null) {
				return null;
			}
			clearinghouseRetVal.Password=GetRevealPassword(clearinghouseRetVal.Password);
			return clearinghouseRetVal;
		}
		#endregion

		#region Insert
		///<summary>Inserts one clearinghouse into the database.  Use this if you know that your clearinghouse will be inserted at the HQ-level.</summary>
		public static long Insert(Clearinghouse clearinghouse) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				clearinghouse.ClearinghouseNum=Meth.GetLong(MethodBase.GetCurrentMethod(),clearinghouse);
				clearinghouse.HqClearinghouseNum=clearinghouse.ClearinghouseNum;
				return clearinghouse.ClearinghouseNum;
			}
			InsuranceCalls.CheckDirect("Clearinghouses.Insert");
			long clearinghouseNum=Crud.ClearinghouseCrud.Insert(clearinghouse);
			clearinghouse.HqClearinghouseNum=clearinghouseNum;
			Crud.ClearinghouseCrud.Update(clearinghouse);
			return clearinghouseNum;
		}
		#endregion

		#region Update

		///<summary>Updates the clearinghouse in the database that has the same primary key as the passed-in clearinghouse.   
		///Use this if you know that your clearinghouse will be updated at the HQ-level, 
		///or if you already have a well-defined clinic-level clearinghouse.  For lists of clearinghouses, use the Sync method instead.</summary>
		public static void Update(Clearinghouse clearinghouse) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),clearinghouse);
				return;
			}
			InsuranceCalls.CheckDirect("Clearinghouses.Update");
			Crud.ClearinghouseCrud.Update(clearinghouse);
		}

		public static void Update(Clearinghouse clearinghouse,Clearinghouse clearinghouseOld) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),clearinghouse,clearinghouseOld);
				return;
			}
			InsuranceCalls.CheckDirect("Clearinghouses.Update");
			Crud.ClearinghouseCrud.Update(clearinghouse,clearinghouseOld);
		}

		///<summary>Syncs a given list of clinic-level clearinghouses to a list of old clinic-level clearinghouses.</summary>
		public static void Sync(List<Clearinghouse> listClearinghousesNew,List<Clearinghouse> listClearinghousesOld) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),listClearinghousesNew,listClearinghousesOld);
				return;
			}
			InsuranceCalls.CheckDirect("Clearinghouses.Sync");
			Crud.ClearinghouseCrud.Sync(listClearinghousesNew,listClearinghousesOld);
		}
		#endregion

		#region Delete
		///<summary>Deletes the passed-in Hq clearinghouse for all clinics.  Only pass in clearinghouses with ClinicNum==0.</summary>
		public static void Delete(Clearinghouse clearinghouseHq) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),clearinghouseHq);
				return;
			}
			if(InsuranceCalls.IsRouted()) {//MA-ROUTE-INS
				ClearinghouseCalls.Delete(clearinghouseHq.ClearinghouseNum);//the defaults too
				return;
			}
			string command="DELETE FROM clearinghouse WHERE ClearinghouseNum = '"+POut.Long(clearinghouseHq.ClearinghouseNum)+"'";
			Db.NonQ(command);
			command="DELETE FROM clearinghouse WHERE HqClearinghouseNum='"+POut.Long(clearinghouseHq.ClearinghouseNum)+"'";
			Db.NonQ(command);
		}

		///<summary>After a delete: sets each default (dental, medical, eligibility) that names the clearinghouse to none. An eligibility default left on it
		///stopped every benefits request, and choosing another dental default did not replace it. Returns true if one was set; the caller signals
		///Prefs.</summary>
		public static bool ClearDefaults(long clearinghouseNum) {
			Meth.NoCheckMiddleTierRole();
			bool isChanged=false;
			PrefName[] arrayPrefNames={ PrefName.ClearinghouseDefaultDent,PrefName.ClearinghouseDefaultMed,PrefName.ClearinghouseDefaultEligibility };
			for(int i=0;i<arrayPrefNames.Length;i++) {
				if(PrefC.GetLong(arrayPrefNames[i])==clearinghouseNum) {
					isChanged|=Prefs.UpdateLong(arrayPrefNames[i],0);
				}
			}
			return isChanged;
		}
		#endregion

		#region Misc Methods

		///<summary>Replaces all clinic-level fields in ClearinghouseHq with non-blank fields 
		///from the clinic-level clearinghouse for the passed-in clinicNum. Non clinic-level fields are not replaced.
		///If Clinics are disabled, uses clearinghouseHq settings.</summary>
		public static Clearinghouse OverrideFields(Clearinghouse clearinghouseHq,long clinicNum) {
			Meth.NoCheckMiddleTierRole();
			//Do not use given clinicNum when clinics are disabled.
			//Otherwise clinic level clearinghouse settings that were set when clinics were enabled would be used
			//and user would have no way of fixing them unless they turned clinics back on.
			//Use unassigned settings since they are what show in the UI when editing clearinghouse settings.
			if(!PrefC.HasClinicsEnabled){ 
				clinicNum=0;
			}
			Clearinghouse clearinghouseClin=Clearinghouses.GetForClinic(clearinghouseHq,clinicNum);
			return OverrideFields(clearinghouseHq,clearinghouseClin);
		}

		///<summary>Replaces all clinic-level fields in ClearinghouseHq with non-blank fields in clearinghouseClin.
		///Non clinic-level fields are commented out and not replaced. A clinic-level field that the clinic's row came without (READS-SETUP) is not known in the result either: the practice's may not be
		///the clinic's.</summary>
		public static Clearinghouse OverrideFields(Clearinghouse clearinghouseHq,Clearinghouse clearinghouseClin) {
			Meth.NoCheckMiddleTierRole();
			if(clearinghouseHq==null) {
				return null;
			}
			Clearinghouse clearinghouseRetVal=clearinghouseHq.Copy();
			if(clearinghouseClin==null) { //if a null clearingHouseClin was passed in, just return clearinghouseHq.
				return clearinghouseRetVal;
			}
			//HqClearinghouseNum must be set for refreshing the cache when deleting.
			clearinghouseRetVal.HqClearinghouseNum=clearinghouseClin.HqClearinghouseNum;
			//ClearinghouseNum must be set so that updates do not create new entries every time.
			clearinghouseRetVal.ClearinghouseNum=clearinghouseClin.ClearinghouseNum;
			//ClinicNum must be set so that the correct clinic is assigned when inserting new clinic level clearinghouses.
			clearinghouseRetVal.ClinicNum=clearinghouseClin.ClinicNum;
			clearinghouseRetVal.IsEraDownloadAllowed=clearinghouseClin.IsEraDownloadAllowed;
			clearinghouseRetVal.IsClaimExportAllowed=clearinghouseClin.IsClaimExportAllowed;
			//fields that should not be replaced are commented out.
			//if(!String.IsNullOrEmpty(clearinghouseClin.Description)) {
			//	clearinghouseRetVal.Description=clearinghouseClin.Description;
			//}
			if(!String.IsNullOrEmpty(clearinghouseClin.ExportPath)) {
				clearinghouseRetVal.ExportPath=clearinghouseClin.ExportPath;
			}
			//if(!String.IsNullOrEmpty(clearinghouseClin.Payors)) {
			//	clearinghouseRetVal.Payors=clearinghouseClin.Payors;
			//}
			//if(clearinghouseClin.Eformat!=0 && clearinghouseClin.Eformat!=null) {
			//	clearinghouseRetVal.Eformat=clearinghouseClin.Eformat;
			//}
			//if(!String.IsNullOrEmpty(clearinghouseClin.ISA05)) {
			//	clearinghouseRetVal.ISA05=clearinghouseClin.ISA05;
			//}
			if(clearinghouseClin.IsKnown(nameof(Clearinghouse.SenderTIN)) && !String.IsNullOrEmpty(clearinghouseClin.SenderTIN)) {
				clearinghouseRetVal.SenderTIN=clearinghouseClin.SenderTIN;
			}
			//if(!String.IsNullOrEmpty(clearinghouseClin.ISA07)) {
			//	clearinghouseRetVal.ISA07=clearinghouseClin.ISA07;
			//}
			//if(!String.IsNullOrEmpty(clearinghouseClin.ISA08)) {
			//	clearinghouseRetVal.ISA08=clearinghouseClin.ISA08;
			//}
			//if(!String.IsNullOrEmpty(clearinghouseClin.ISA15)) {
			//	clearinghouseRetVal.ISA15=clearinghouseClin.ISA15;
			//}
			if(clearinghouseClin.IsKnown(nameof(Clearinghouse.Password)) && !String.IsNullOrEmpty(clearinghouseClin.Password)) {
				clearinghouseRetVal.Password=clearinghouseClin.Password;
			}
			if(!String.IsNullOrEmpty(clearinghouseClin.ResponsePath)) {
				clearinghouseRetVal.ResponsePath=clearinghouseClin.ResponsePath;
			}
			//if(clearinghouseClin.CommBridge!=0 && clearinghouseClin.CommBridge!=null) {
			//	clearinghouseRetVal.CommBridge=clearinghouseClin.CommBridge;
			//}
			if(clearinghouseClin.IsKnown(nameof(Clearinghouse.ClientProgram)) && !String.IsNullOrEmpty(clearinghouseClin.ClientProgram)) {
				clearinghouseRetVal.ClientProgram=clearinghouseClin.ClientProgram;
			}
			//clearinghouseRetVal.LastBatchNumber=;//Not editable is UI and should not be updated here.  See GetNextBatchNumber() above.
			//if(clearinghouseClin.ModemPort!=0 && clearinghouseClin.ModemPort!=null) {
			//	clearinghouseRetVal.ModemPort=clearinghouseClin.ModemPort;
			//}
			if(clearinghouseClin.IsKnown(nameof(Clearinghouse.LoginID)) && !String.IsNullOrEmpty(clearinghouseClin.LoginID)) {
				clearinghouseRetVal.LoginID=clearinghouseClin.LoginID;
			}
			if(!String.IsNullOrEmpty(clearinghouseClin.SenderName)) {
				clearinghouseRetVal.SenderName=clearinghouseClin.SenderName;
			}
			if(!String.IsNullOrEmpty(clearinghouseClin.SenderTelephone)) {
				clearinghouseRetVal.SenderTelephone=clearinghouseClin.SenderTelephone;
			}
			//if(!String.IsNullOrEmpty(clearinghouseClin.GS03)) {
			//	clearinghouseRetVal.GS03=clearinghouseClin.GS03;
			//}
			//if(!String.IsNullOrEmpty(clearinghouseClin.ISA02)) {
			//	clearinghouseRetVal.ISA02=clearinghouseClin.ISA02;
			//}
			//if(!String.IsNullOrEmpty(clearinghouseClin.ISA04)) {
			//	clearinghouseRetVal.ISA04=clearinghouseClin.ISA04;
			//}
			//if(!String.IsNullOrEmpty(clearinghouseClin.ISA16)) {
			//	clearinghouseRetVal.ISA16=clearinghouseClin.ISA16;
			//}
			//if(!String.IsNullOrEmpty(clearinghouseClin.SeparatorData)) {
			//	clearinghouseRetVal.SeparatorData=clearinghouseClin.SeparatorData;
			//}
			//if(!String.IsNullOrEmpty(clearinghouseClin.SeparatorSegment)) {
			//	clearinghouseRetVal.SeparatorSegment=clearinghouseClin.SeparatorSegment;
			//}
			if(clearinghouseClin.IsKnown(nameof(Clearinghouse.LocationID)) && !String.IsNullOrEmpty(clearinghouseClin.LocationID)) {
				clearinghouseRetVal.LocationID=clearinghouseClin.LocationID;
			}
			clearinghouseRetVal.IsAttachmentSendAllowed=clearinghouseClin.IsAttachmentSendAllowed;
			//Open Dental 25.2: XConnect is turned on per clinic, like attachment sending.
			if(clearinghouseClin.IsKnown(nameof(Clearinghouse.EnableXConnect))) {
				clearinghouseRetVal.EnableXConnect=clearinghouseClin.EnableXConnect;
			}
			clearinghouseRetVal.SetNotKnownAs(clearinghouseClin,nameof(Clearinghouse.SenderTIN),nameof(Clearinghouse.Password),nameof(Clearinghouse.ClientProgram),nameof(Clearinghouse.LoginID),
				nameof(Clearinghouse.LocationID),nameof(Clearinghouse.EnableXConnect));
			return clearinghouseRetVal;
		}

		///<summary>The security log lines for XConnect being turned on or off (Open Dental 25.2: "XConnect enabled/disabled for clearinghouse X,
		///clinic Y"), comparing the HQ row and the clinic override rows before and after an edit in Clearinghouse Setup. A clinic row that is new is
		///compared with the HQ row as it was, which is what the clinic used before. funcGetClinicAbbr may be null.</summary>
		public static List<string> GetXConnectChangeLogLines(Clearinghouse clearinghouseHqOld,Clearinghouse clearinghouseHqNew,
			List<Clearinghouse> listClearinghousesClinOld,List<Clearinghouse> listClearinghousesClinNew,Func<long,string> funcGetClinicAbbr)
		{
			Meth.NoCheckMiddleTierRole();
			List<string> listLines=new List<string>();
			string description=clearinghouseHqNew?.Description??clearinghouseHqOld?.Description??"";
			bool isEnabledHqOld=clearinghouseHqOld!=null && clearinghouseHqOld.EnableXConnect;
			if(clearinghouseHqNew!=null && clearinghouseHqNew.EnableXConnect!=isEnabledHqOld) {
				listLines.Add("XConnect "+(clearinghouseHqNew.EnableXConnect ? "enabled" : "disabled")+" for clearinghouse "+description+", clinic "
					+GetClinicLabel(0,funcGetClinicAbbr));
			}
			List<Clearinghouse> listClinOld=listClearinghousesClinOld??new List<Clearinghouse>();
			List<Clearinghouse> listClinNew=listClearinghousesClinNew??new List<Clearinghouse>();
			foreach(Clearinghouse clearinghouseClinNew in listClinNew.GroupBy(x => x.ClinicNum).Select(x => x.First())) {
				Clearinghouse clearinghouseClinOld=listClinOld.FirstOrDefault(x => x.ClinicNum==clearinghouseClinNew.ClinicNum);
				bool isEnabledOld=clearinghouseClinOld==null ? isEnabledHqOld : clearinghouseClinOld.EnableXConnect;
				if(clearinghouseClinNew.EnableXConnect==isEnabledOld) {
					continue;
				}
				listLines.Add("XConnect "+(clearinghouseClinNew.EnableXConnect ? "enabled" : "disabled")+" for clearinghouse "+description+", clinic "
					+GetClinicLabel(clearinghouseClinNew.ClinicNum,funcGetClinicAbbr));
			}
			return listLines;
		}

		private static string GetClinicLabel(long clinicNum,Func<long,string> funcGetClinicAbbr) {
			string abbr=null;
			if(funcGetClinicAbbr!=null) {
				try {
					abbr=funcGetClinicAbbr(clinicNum);
				}
				catch(Exception ex) {
					ex.DoNothing();
				}
			}
			if(string.IsNullOrWhiteSpace(abbr)) {
				return clinicNum==0 ? "Headquarters" : clinicNum.ToString();
			}
			return abbr;
		}

		///<summary>The claim report timer's retrieval.</summary>
		public static void RetrieveReportsAutomatic(bool isAllClinics) {
			Meth.NoCheckMiddleTierRole();
			//CLAIMS-MOVE-10 (E11): the API imports every report of the claims it sends; the program retrieves and imports none. LEGACY-SEND: also when the API keeps the claims and does not answer
			//now: what was fetched could not be imported, so it is due again at the next turn. But what waits in the mailboxes of Canada's networks only the program can fetch, whoever sends the other claims.
			bool isForCanadaAlone=OpenPmsApiClearinghouse.IsSendingTheApis();
			if(isForCanadaAlone && !ClaimsLegacySetting.IsMailboxOfCanadaFetched()) {
				return;
			}
			List<long> listClinicNums=new List<long>();
			if(isAllClinics) {
				listClinicNums=Clinics.GetDeepCopy(true).Select(x => x.ClinicNum).ToList();
				listClinicNums.Add(0);//Include HQ.  Especially important for organizations not using Clinics.
			}
			else {
				listClinicNums=new List<long> { Clinics.ClinicNum };
			}
			Result result=IsTimeToRetrieveReports(true);
			bool isTimeToRetrieve=result.IsSuccess;
			string dateTimeLastOld=PrefC.GetStringNoCache(PrefName.ClaimReportReceiveLastDateTime);
			if(isTimeToRetrieve) {
				Prefs.UpdateDateT(PrefName.ClaimReportReceiveLastDateTime,DateTime.Now);
			}
			ClaimLaunchReport claimLaunchReport=new ClaimLaunchReport();
			List<Clearinghouse> listClearinghouses=GetDeepCopy();
			if(isForCanadaAlone) {
				listClearinghouses.RemoveAll(x => x.Eformat!=ElectronicClaimFormat.Canadian);
			}
			long clearinghouseNumDefault=PrefC.GetLong(PrefName.ClearinghouseDefaultDent);
			for(int i=0;i<listClearinghouses.Count;i++) {
				Clearinghouse clearinghouseHq=listClearinghouses[i];
				Clearinghouse clearinghouseClin;
				for(int j=0;j<listClinicNums.Count;j++) {
					clearinghouseClin=OverrideFields(clearinghouseHq,listClinicNums[j]);
					RetrieveReportsAutomaticHelper(clearinghouseClin,clearinghouseHq,clearinghouseNumDefault,isTimeToRetrieve,claimLaunchReport);
				}
			}
			if(isTimeToRetrieve && claimLaunchReport.IsFolderInUse) {
				//LEGACY-SEND: another computer is sending from WebMD's folder. These reports were not retrieved, so it is still time: the next turn, not the next day.
				Prefs.UpdateString(PrefName.ClaimReportReceiveLastDateTime,dateTimeLastOld);
			}
		}

		///<summary>Returns true if it is time to retrieve reports.</summary>
		private static Result IsTimeToRetrieveReports(bool isAutomaticMode,IODProgressExtended odProgressExtended=null) {
			Meth.NoCheckMiddleTierRole();
			Result result=new Result();
			odProgressExtended=odProgressExtended??new ODProgressExtendedNull();
			DateTime dateTimeLastReport=PIn.DateT(PrefC.GetStringNoCache(PrefName.ClaimReportReceiveLastDateTime));
			double minutesClaimReportReceiveInternal=PIn.Double(PrefC.GetStringNoCache(PrefName.ClaimReportReceiveInterval));//Interval in minutes.
			DateTime timeToReceive=DateTime.Now.Date+PrefC.GetDateT(PrefName.ClaimReportReceiveTime).TimeOfDay;
			double minutesDiff=DateTime.Now.Subtract(dateTimeLastReport).TotalMinutes;
			result.Msg="";
			if(isAutomaticMode) {
				//CATCHUP-PROG (docs/specs/catch-up-program.md, section 2): in time mode, due when the last run is before the most recent set time.
				if(!IsTimeToRetrieveAutomatic(DateTime.Now,dateTimeLastReport,minutesClaimReportReceiveInternal,timeToReceive)) {
					result.IsSuccess=false;
					return result;
				}
			}
			else if(minutesDiff < 1) {
				//When the user presses the Get Reports button manually we allow them to get reports up to once per minute
				result.Msg=Lans.g(odProgressExtended.LanThis,"Reports can only be retrieved once per minute.");
				odProgressExtended.UpdateProgress(Lans.g(odProgressExtended.LanThis,"Reports can only be retrieved once per minute. Attempting to import manually downloaded reports."));
				result.IsSuccess=false;
				return result;
			}
			result.IsSuccess=true;
			return result;
		}

		///<summary>CATCHUP-PROG: true when the claim report timer should retrieve now, read from the preferences (the last run from the database).
		///The thread asks this each minute in time mode before it does anything else.</summary>
		public static bool IsTimeToRetrieveReportsAutomatic() {
			Meth.NoCheckMiddleTierRole();
			return IsTimeToRetrieveReports(true).IsSuccess;
		}

		///<summary>CATCHUP-PROG (docs/specs/catch-up-program.md, section 2): the automatic retrieval's rule, free of the database. Interval mode
		///(intervalMinutes not 0): due once intervalMinutes have passed since dateTimeLast. Time mode: due when dateTimeLast is before the most
		///recent set time (GetLastReceiveTime), so it runs at the time every day and once after a missed day, never twice.</summary>
		public static bool IsTimeToRetrieveAutomatic(DateTime dateTimeNow,DateTime dateTimeLast,double intervalMinutes,DateTime timeOfDay) {
			if(intervalMinutes!=0) {
				return dateTimeNow.Subtract(dateTimeLast).TotalMinutes>=intervalMinutes;
			}
			return dateTimeLast<GetLastReceiveTime(dateTimeNow,timeOfDay);
		}

		///<summary>CATCHUP-PROG: the most recent set time at or before dateTimeNow: today's once it has come, otherwise yesterday's. Only the time
		///of day of timeOfDay counts.</summary>
		public static DateTime GetLastReceiveTime(DateTime dateTimeNow,DateTime timeOfDay) {
			DateTime dateTimeToday=dateTimeNow.Date+timeOfDay.TimeOfDay;
			if(dateTimeNow<dateTimeToday) {
				return dateTimeToday.AddDays(-1);
			}
			return dateTimeToday;
		}

		private static void RetrieveReportsAutomaticHelper(Clearinghouse clearinghouseClin,Clearinghouse clearinghouseHq,long clearinghouseNumDefault
			,bool isTimeToRetrieve,ClaimLaunchReport claimLaunchReport)
		{
			//API-EVENTS: the OpenPMS API's clearinghouse needs no folder (its reports are imported as they come, CH-API); before, one without a folder
			//was never retrieved automatically.
			if(!Directory.Exists(clearinghouseClin.ResponsePath) && clearinghouseClin.CommBridge!=EclaimsCommBridge.OpenPmsApi) {
				return;
			}
			if(clearinghouseHq.ClearinghouseNum==clearinghouseNumDefault) {//If it's the default dental clearinghouse
				RetrieveAndImport(clearinghouseClin,true,isTimeToRetrieve: isTimeToRetrieve,claimLaunchReport: claimLaunchReport);
			}
			else if(clearinghouseHq.Eformat==ElectronicClaimFormat.None) {//And the format is "None" (accessed from all regions)
				RetrieveAndImport(clearinghouseClin,true,isTimeToRetrieve: isTimeToRetrieve,claimLaunchReport: claimLaunchReport);
			}
			else if(clearinghouseHq.CommBridge==EclaimsCommBridge.BCBSGA) {
				//The BCBS Georgia dial-up terminal was removed (BCBSGA-CUT), so nothing is retrieved: this branch only dialed.
			}
			else if(clearinghouseHq.Eformat==ElectronicClaimFormat.Canadian && CultureInfo.CurrentCulture.Name.EndsWith("CA")) {
				//Or the Eformat is Canadian and the region is Canadian.  In Canada, the "Outstanding Reports" are received upon request.
				//Canadian reports must be retrieved using an office num and valid provider number for the office,
				//which will cause all reports for that office to be returned.
				//Here we loop through all providers and find CDAnet providers with a valid provider number and office number, and we only send
				//one report download request for one provider from each office.  For most offices, the loop will only send a single request.
				if(Eclaims.CanadianRequester.IsUsed() && ClaimsLegacySetting.GetCanadaSendRefusal(clearinghouseClin)!="") {
					return;//LEGACY-SEND (LS-7): nothing may be asked; staff read why where they ask themselves
				}
				List<Provider> listProviders=Providers.GetDeepCopy(true);
				List<string> listOfficeNums=new List<string>();
				for(int j=0;j<listProviders.Count;j++) {//Get all unique office numbers from the providers.
					if(!listProviders[j].IsCDAnet || listProviders[j].NationalProvID=="" || listProviders[j].CanadianOfficeNum=="") {
						continue;
					}
					if(!listOfficeNums.Contains(listProviders[j].CanadianOfficeNum)) {//Ignore duplicate office numbers.
						listOfficeNums.Add(listProviders[j].CanadianOfficeNum);
						try {
							clearinghouseHq=Eclaims.Canadian.GetCanadianClearinghouseHq(null);
							clearinghouseClin=Clearinghouses.OverrideFields(clearinghouseHq,Clinics.ClinicNum);
							//Run both version 02 and version 04 reports for all carriers and all networks.
							Eclaims.CanadianOutput.GetOutstandingForDefault(listProviders[j]);
						}
						catch(Exception ex) {//the other offices' reports go on; these are asked for again the next time
							FailureLog.Write("The Canadian outstanding reports of provider "+listProviders[j].ProvNum+" could not be retrieved",ex);
						}
					}
				}
			}
			else if(clearinghouseHq.Eformat==ElectronicClaimFormat.Dutch && CultureInfo.CurrentCulture.Name.EndsWith("DE")) {
				//Or the Eformat is German and the region is German
				RetrieveAndImport(clearinghouseClin,true,isTimeToRetrieve: isTimeToRetrieve,claimLaunchReport: claimLaunchReport);
			}
			else if(clearinghouseHq.Eformat!=ElectronicClaimFormat.Canadian
				&& clearinghouseHq.Eformat!=ElectronicClaimFormat.Dutch
				&& CultureInfo.CurrentCulture.Name.EndsWith("US")) //Or the Eformat is in any other format and the region is US
			{
				RetrieveAndImport(clearinghouseClin,true,isTimeToRetrieve: isTimeToRetrieve,claimLaunchReport: claimLaunchReport);
			}
		}

		///<summary>LEGACY-SEND: RetrieveReports, with what the connection signs in with, for the whole fetch (LegacyRequests.RunSignedIn). The others take their files from a folder, or start the vendor's program.</summary>
		private static string RetrieveReportsSignedIn(Clearinghouse clearinghouseClin,bool isAutomaticMode,IODProgressExtended odProgressExtended,ClaimLaunchReport claimLaunchReportAll) {
			if(!clearinghouseClin.CommBridge.In(EclaimsCommBridge.ClaimConnect,EclaimsCommBridge.EDS,EclaimsCommBridge.EmdeonMedical,EclaimsCommBridge.DentiCal,EclaimsCommBridge.MercuryDE,EclaimsCommBridge.WebMD)) {
				return RetrieveReports(clearinghouseClin,isAutomaticMode,odProgressExtended,claimLaunchReportAll);
			}
			try {
				return LegacyRequests.RunSignedIn(LegacyRequests.KindReportFetch,clearinghouseClin,0,x => RetrieveReports(x.ClearinghouseClin,isAutomaticMode,odProgressExtended,claimLaunchReportAll),
					x => x,isBackground:isAutomaticMode);
			}
			catch(ODException ex) when(LegacyRequests.IsWithSignIn()) {//most of all: it was not begun
				return Lans.g("FormClaimReports","Error retrieving.")+"\r\n"+ex.Message;
			}
		}

		private static string RetrieveReports(Clearinghouse clearinghouseClin,bool isAutomaticMode,IODProgressExtended odProgressExtended=null,ClaimLaunchReport claimLaunchReportAll=null) {
			odProgressExtended=odProgressExtended??new ODProgressExtendedNull();
			odProgressExtended.UpdateProgress(Lans.g(odProgressExtended.LanThis,"Beginning report retrieval..."),"reports","0%");
			if(odProgressExtended.IsPauseOrCancel()) {
				return Lans.g(odProgressExtended.LanThis,"Process canceled by user.");
			}
			StringBuilder stringBuilder=new StringBuilder();
			if(Plugins.HookMethod(null,"Clearinghouses.RetrieveReports_afterProgressPauseOrCancel",clearinghouseClin,stringBuilder,odProgressExtended)) {
				return stringBuilder.ToString();
			}
			if(clearinghouseClin.ISA08=="113504607") {//TesiaLink
																								//But the import will still happen
				return "";
			}
			if(clearinghouseClin.CommBridge==EclaimsCommBridge.None
				|| clearinghouseClin.CommBridge==EclaimsCommBridge.Renaissance
				|| clearinghouseClin.CommBridge==EclaimsCommBridge.RECS) 
			{
				return "";
			}
			if(clearinghouseClin.CommBridge==EclaimsCommBridge.WebMD) {
				Eclaims.ClaimLaunchReport claimLaunchReport=new Eclaims.ClaimLaunchReport();
				ClaimLaunchResult claimLaunchResult=WebMD.Launch(clearinghouseClin,0,isAutomaticMode,odProgressExtended,claimLaunchReport);
				if(claimLaunchReportAll!=null) {
					claimLaunchReportAll.IsFolderInUse|=claimLaunchReport.IsFolderInUse;
				}
				if(claimLaunchReport.Notice!="") {
					odProgressExtended.UpdateProgress(claimLaunchReport.Notice);
				}
				if(!claimLaunchResult.IsSent) {
					return Lans.g("FormClaimReports","Error retrieving.")+"\r\n"+claimLaunchResult.Reason;
				}
			}
			else if(clearinghouseClin.CommBridge==EclaimsCommBridge.BCBSGA) {
				//The BCBS Georgia dial-up terminal was removed (BCBSGA-CUT). Get Reports says so; the automatic retrieval stays quiet. Reports
				//downloaded by hand are still imported by RetrieveAndImport.
				if(isAutomaticMode) {
					return "";
				}
				return Lans.g("FormClaimReports","Error retrieving.")+"\r\n"+Lans.g("Eclaims",Eclaims.Eclaims.BCBSGA_NOT_AVAILABLE_MESSAGE);
			}
			else if(clearinghouseClin.CommBridge==EclaimsCommBridge.ClaimConnect) {
				if(!Directory.Exists(clearinghouseClin.ResponsePath)) {
					//The clearinghouse report path is not setup.  Therefore, the customer does not use ClaimConnect reports via web services.
					if(isAutomaticMode) {//The user opened FormClaimsSend, or FormOpenDental called this function automatically.
						return "";//Suppress error message.
					}
					else {//The user pressed the Get Reports button manually.
								//This cannot happen, because the user is blocked by the UI before they get to this point.
					}
				}
				else if(!ClaimConnect.Retrieve(clearinghouseClin,odProgressExtended)) {
					if(ClaimConnect.ErrorMessage.Contains(": 150\r\n")) {//Error message 150 "Service Not Contracted"
						if(isAutomaticMode) {//The user opened FormClaimsSend, or FormOpenDental called this function automatically.
							return "";//Pretend that there is no error when loading FormClaimsSend for those customers who do not pay for ERA service.
						}
						else {//The user pressed the Get Reports button manually.
									//The old way.  Some customers still prefer to go to the dentalxchange web portal to view reports because the ERA service costs money.
							try {
								ODFileUtils.ShellOpen(@"http://www.dentalxchange.com");
							}
							catch(Exception ex) {
								ex.DoNothing();
								return Lans.g("FormClaimReports","Could not locate the site.");
							}
						}
					}
					return Lans.g("FormClaimReports","Error retrieving.")+"\r\n"+ClaimConnect.ErrorMessage;
				}
			}
			else if(clearinghouseClin.CommBridge==EclaimsCommBridge.AOS) {
				try {
					//This path would never exist on Unix, so no need to handle back slashes.
					ODFileUtils.ProcessStart(@"C:\Program files\AOS\AOSCommunicator\AOSCommunicator.exe");
				}
				catch {
					return Lans.g("FormClaimReports","Could not locate the file.");
				}
			}
			else if(clearinghouseClin.CommBridge==EclaimsCommBridge.MercuryDE) {
				ClaimLaunchResult claimLaunchResult=MercuryDE.Launch(clearinghouseClin,0,odProgressExtended);
				if(!claimLaunchResult.IsSent) {
					return Lans.g("FormClaimReports","Error retrieving.")+"\r\n"+claimLaunchResult.Reason;
				}
			}
			else if(clearinghouseClin.CommBridge==EclaimsCommBridge.EmdeonMedical) {
				if(!EmdeonMedical.Retrieve(clearinghouseClin,odProgressExtended)) {
					return Lans.g("FormClaimReports","Error retrieving.")+"\r\n"+EmdeonMedical.ErrorMessage;
				}
			}
			else if(clearinghouseClin.CommBridge==EclaimsCommBridge.DentiCal) {
				ClaimLaunchResult claimLaunchResult=DentiCal.Launch(clearinghouseClin,0,odProgressExtended);
				if(!claimLaunchResult.IsSent) {
					return Lans.g("FormClaimReports","Error retrieving.")+"\r\n"+claimLaunchResult.Reason;
				}
			}
			else if(clearinghouseClin.CommBridge==EclaimsCommBridge.EDS) {
				List<string> listEdsErrors=new List<string>();
				if(!EDS.Retrieve277s(clearinghouseClin,odProgressExtended)) {
					listEdsErrors.Add(Lans.g("FormClaimReports","Error retrieving.")+"\r\n"+EDS.ErrorMessage);
				}
				if(!EDS.Retrieve835s(clearinghouseClin,odProgressExtended)) {
					listEdsErrors.Add(Lans.g("FormClaimReports","Error retrieving.")+"\r\n"+EDS.ErrorMessage);
				}
				if(listEdsErrors.Count>0) {
					return string.Join("\r\n",listEdsErrors);
				}
			}
			else if(clearinghouseClin.CommBridge==EclaimsCommBridge.OpenPmsApi) {
				//CH-API (docs/specs/clearinghouse-openpms-api.md, 4): each report is imported as it comes, then acknowledged; no files.
				return OpenPmsApiClearinghouse.RetrieveReports(OpenPmsApiClearinghouse.CreateClient(),clearinghouseClin,Security.CurUser?.UserNum??0,
					odProgressExtended);
			}
			else if(clearinghouseClin.CommBridge==EclaimsCommBridge.Lantek) {
				try {
					//This path would never exist on Unix, so no need to handle back slashes.
					ODFileUtils.ProcessStart(@"C:\Lantek\Program\Trakker.exe");
				}
				catch {
					return Lans.g("FormClaimReports","Could not locate the file.");
				}
			}
			return "";
		}

		///<summary>Takes any files found in the reports folder for the clearinghouse, and imports them into the database.
		///Moves the original file into an Archive sub folder.
		///Returns a string with any errors that occurred.
		///LEGACY-SEND: isThroughApi, the OpenPMS API keeps the claims and imports them (LegacyReports).</summary>
		private static string ImportReportFiles(Clearinghouse clearinghouseClin,IODProgressExtended odProgressExtended=null,bool isThroughApi=false,bool isAutomaticMode=false) { //uses clinic-level clearinghouse where necessary.
			odProgressExtended=odProgressExtended??new ODProgressExtendedNull();
			if(!Directory.Exists(clearinghouseClin.ResponsePath)) {
				return Lans.g("FormClaimReports","Report directory does not exist")+": "+clearinghouseClin.ResponsePath+"\r\n"+Lans.g("FormClaimReports","Go to Setup, Family / Insurance, Clearinghouses, and double-click the desired clearinghouse to update the path.");
			}
			if(clearinghouseClin.Eformat==ElectronicClaimFormat.Canadian||clearinghouseClin.Eformat==ElectronicClaimFormat.Ramq) {
				//the report path is shared with many other important files.  Do not process anything.  Comm is synchronous only.
				return "";
			}
			odProgressExtended.UpdateProgress(Lans.g(odProgressExtended.LanThis,"Reading download files"),"reports","55%",55);
			if(odProgressExtended.IsPauseOrCancel()) {
				return Lans.g(odProgressExtended.LanThis,"Import canceled by user.");
			}
			List<string> listFiles;
			string pathToArchiveDir;
			try {
				listFiles=Directory.GetFiles(clearinghouseClin.ResponsePath).ToList();
				pathToArchiveDir=ODFileUtils.CombinePaths(clearinghouseClin.ResponsePath,"Archive"+"_"+DateTime.Now.Year.ToString());
				if(!Directory.Exists(pathToArchiveDir)) {
					Directory.CreateDirectory(pathToArchiveDir);
				}
			}
			catch(UnauthorizedAccessException ex) {
				ex.DoNothing();
				return Lans.g("FormClaimReports","Access to the Report Path is denied.  Try running as administrator or contact your network administrator.");
			}
			List<string> listFilesFailedToMove=new List<string>();
			List<string> listFilesFailedToImport=new List<string>();
			odProgressExtended.UpdateProgress(Lans.g(odProgressExtended.LanThis,"Files read."));
			odProgressExtended.UpdateProgress(Lans.g(odProgressExtended.LanThis,"Importing files"),"reports","83%",83);
			if(listFiles.Count>0) {
				odProgressExtended.UpdateProgressDetailed(Lans.g(odProgressExtended.LanThis,"Importing"),tagString:"import");//add a new progress bar for imports if there are any to import
			}
			else {
				odProgressExtended.UpdateProgress(Lans.g(odProgressExtended.LanThis,"No files to import."));
			}
			if(isThroughApi) {
				return LegacyReports.ImportFiles(LegacySender.MakeApi(isBackground:isAutomaticMode),clearinghouseClin.HqClearinghouseNum,listFiles,pathToArchiveDir,x => {
					odProgressExtended.UpdateProgress(Lans.g(odProgressExtended.LanThis,"Importing")+" "+x+" / "+listFiles.Count,"import",x*100/listFiles.Count+"%",x*100/listFiles.Count);
					return odProgressExtended.IsPauseOrCancel();
				});
			}
			for(int i=0;i<listFiles.Count;i++) {
				int percentUpdated=(i/listFiles.Count)*100;
				odProgressExtended.UpdateProgress(Lans.g(odProgressExtended.LanThis,"Importing")+" "+i+" / "+listFiles.Count,"import",percentUpdated+"%",percentUpdated);
				if(odProgressExtended.IsPauseOrCancel()) {
					return Lans.g(odProgressExtended.LanThis,"Import canceled by user.");
				}
				string pathToFileSource=listFiles[i];
				string pathToFileDestination=ODFileUtils.CombinePaths(pathToArchiveDir,Path.GetFileName(listFiles[i]));
				try {
					File.Move(pathToFileSource,pathToFileDestination);
				}
				catch(Exception ex) {
					ex.DoNothing();//OK to continue, since ProcessIncomingReport() above saved the raw report into the etrans table.
					listFilesFailedToMove.Add(pathToFileSource);
					continue;//Skip current report file and leave in folder to processing later.
				}
				try {
					Etranss.ProcessIncomingReport(
						File.GetCreationTime(pathToFileDestination),
						clearinghouseClin.HqClearinghouseNum,
						File.ReadAllText(pathToFileDestination),
						Security.CurUser.UserNum);
				}
				catch(Exception ex) {
					ex.DoNothing();
					listFilesFailedToImport.Add(pathToFileSource);
					File.Move(pathToFileDestination,pathToFileSource);//Move file back so that the archived folder only contains succesfully processed reports.
				}
			}string errorMessage="";
			if(listFilesFailedToMove.Count>0) {
				errorMessage=Lans.g("FormClaimReports","Failed to move the following files to archive folder due to permission issues or duplicate file names:")
					+"\r\n"+string.Join(",\r\n",listFilesFailedToMove);
			}
			if(listFilesFailedToImport.Count>0) {
				errorMessage+="\r\n\r\n"+Lans.g("FormClaimReports","Failed to process following files due to malformed data:")
					+"\r\n"+string.Join(",\r\n",listFilesFailedToImport);
			}
			return errorMessage;
		}

		///<summary></summary>
		public static string RetrieveAndImport(Clearinghouse clearinghouse,bool isAutomaticMode,IODProgressExtended odProgressExtended=null
			,bool isTimeToRetrieve=false,ClaimLaunchReport claimLaunchReport=null)
		{
			Meth.NoCheckMiddleTierRole();
			odProgressExtended=odProgressExtended??new ODProgressExtendedNull();
			Api.ClaimsSender claimsSender;
			try {
				claimsSender=Api.ApiClaims.GetSender();
			}
			catch(Api.ApiAreaUnavailableException ex) {//LEGACY-SEND: nothing is fetched that could not be imported
				return isAutomaticMode ? "" : ex.Message;
			}
			if(claimsSender==Api.ClaimsSender.Api) {
				//CLAIMS-MOVE-10 (E11): the API imports every report of the claims it sends; nothing is retrieved or read from a folder here.
				return isAutomaticMode ? "" : Lans.g("FormClaimReports",OpenPmsApiClearinghouse.MessageReportsImportedByApi);
			}
			Result result=IsTimeToRetrieveReports(isAutomaticMode,odProgressExtended);
			string errorMessage=result.Msg;
			bool doRetrieveReports=isTimeToRetrieve || (!isAutomaticMode && result.IsSuccess);			
			if(doRetrieveReports) {//Timer interval OK.  Now we can retrieve the reports from web services.
				if(!isAutomaticMode) {
					Prefs.UpdateDateT(PrefName.ClaimReportReceiveLastDateTime,DateTime.Now);
				}
				errorMessage=RetrieveReportsSignedIn(clearinghouse,isAutomaticMode,odProgressExtended,claimLaunchReport);
				if(errorMessage!="") {
					odProgressExtended.UpdateProgress(Lans.g(odProgressExtended.LanThis,"Error getting reports, attempting to import manually downloaded reports."));
				}
				odProgressExtended.UpdateProgress(Lans.g(odProgressExtended.LanThis,"Report retrieval successful. Attempting to import."));
				//Don't return yet even if there was an error. This is so that Open Dental will automatically import reports that have been manually
				//downloaded to the Reports folder.
			}
			if(isAutomaticMode && clearinghouse.ResponsePath.Trim()=="") {
				return "";//The user opened FormClaimsSend, or FormOpenDental called this function automatically.
			}
			if(odProgressExtended.IsPauseOrCancel()) {
				odProgressExtended.UpdateProgress(Lans.g(odProgressExtended.LanThis,"Canceled by user."));
				return errorMessage;
			}
			if(clearinghouse.CommBridge==EclaimsCommBridge.OpenPmsApi && clearinghouse.ResponsePath.Trim()=="") {
				//CH-API: the OpenPMS API's reports were imported as they came; there is no folder to read.
				return errorMessage;
			}
			string importErrors=ImportReportFiles(clearinghouse,odProgressExtended,claimsSender==Api.ClaimsSender.ProgramAskingApi,isAutomaticMode);
			if(!string.IsNullOrWhiteSpace(importErrors)) {
				if(string.IsNullOrWhiteSpace(errorMessage)) {
					errorMessage=importErrors;
					odProgressExtended.UpdateProgress(Lans.g(odProgressExtended.LanThis,"Error importing."));
				}
				else {
					errorMessage+="\r\n"+importErrors;
				}
			}
			if(string.IsNullOrWhiteSpace(errorMessage) && string.IsNullOrWhiteSpace(importErrors)) {
				odProgressExtended.UpdateProgress(Lans.g(odProgressExtended.LanThis,"Import successful."));
			}
			return errorMessage;
		}

		///<summary>Returns and error message to display to the user if default clearinghouses are not set up; Otherwise, empty string.</summary>
		public static string CheckClearinghouseDefaults() {
			Meth.NoCheckMiddleTierRole();
			if(PrefC.GetLong(PrefName.ClearinghouseDefaultDent)==0) {
				return Lans.g("ContrAccount","No default dental clearinghouse defined.");
			}
			if(PrefC.GetBool(PrefName.ShowFeatureMedicalInsurance) && PrefC.GetLong(PrefName.ClearinghouseDefaultMed)==0) {
				return Lans.g("ContrAccount","No default medical clearinghouse defined.");
			}
			return "";
		}
		
		///<summary>Calling methods will typically pass in all non-HQ clearinghouses (overrides).
		///This method will "sync" any clearinghouses that are associated to the same HQ Clearinghouse and Clinic with the values from clearinghouseNew.
		///This method is only used in FormClearinghouseEdit.cs to defend against DB's with duplicate override rows.
		///Loops through the list of overrides and updates each clearinghouse override associated to clearinghouseNew.ClinicNum.
		///This was put into a centralized method for unit testing purposes. For more details see jobnum 11387.</summary>
		///<param name="listClearinghousesOverrides">A list of all non-HQ clearinghouses which this method will manipulate (Clearinghouse overrides).</param>
		///<param name="clearinghouseNew">The new Clearinghouse override object.  ClinicNum will be used from this clearinghouse.</param>
		public static void SyncOverridesForClinic(ref List<Clearinghouse> listClearinghousesOverrides,Clearinghouse clearinghouseNew) {
			Meth.NoCheckMiddleTierRole();//Out parameter.
			if(clearinghouseNew.ClinicNum==0) {
				return;//Nothing to do when the ClinicNum associated to clearinghouseNew is 0.
			}
			//Get all clearinghouse overrides that are associated to the same HQ clearinghouse and clinic.
			for(int i=0;i<listClearinghousesOverrides.Count;i++) {
				if(listClearinghousesOverrides[i].HqClearinghouseNum!=clearinghouseNew.HqClearinghouseNum
					|| listClearinghousesOverrides[i].ClinicNum!=clearinghouseNew.ClinicNum)
				{
					continue;
				}
				//Take all of the values from clearinghouseNew and put them into the current clearinghouseOverride (sync them).
				//Make sure to preserve the ClearinghouseNum of the override before syncing the values.
				long clearinghouseNumOverride=listClearinghousesOverrides[i].ClearinghouseNum;
				listClearinghousesOverrides[i]=clearinghouseNew.Copy();
				listClearinghousesOverrides[i].ClearinghouseNum=clearinghouseNumOverride;
			}
		}


		#endregion
	}
}