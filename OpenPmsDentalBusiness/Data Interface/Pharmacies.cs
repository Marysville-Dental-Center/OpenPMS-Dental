using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Data;
using System.Linq;
using System.Reflection;

namespace OpenPmsDentalBusiness{
	///<summary></summary>
	public class Pharmacies{
		#region CachePattern
		private class PharmacyCache : CacheListAbs<Pharmacy> {
			protected override List<Pharmacy> GetCacheFromDb() {
				string command="SELECT * FROM pharmacy ORDER BY StoreName";
				return Crud.PharmacyCrud.SelectMany(command);
			}
			protected override List<Pharmacy> TableToList(DataTable table) {
				return Crud.PharmacyCrud.TableToList(table);
			}
			protected override Pharmacy Copy(Pharmacy pharmacy) {
				return pharmacy.Copy();
			}
			protected override DataTable ListToTable(List<Pharmacy> listPharmacies) {
				return Crud.PharmacyCrud.ListToTable(listPharmacies,"Pharmacy");
			}
			protected override void FillCacheIfNeeded() {
				Pharmacies.GetTableFromCache(false);
			}
		}

		///<summary>The object that accesses the cache in a thread-safe manner.</summary>
		private static PharmacyCache _pharmacyCache=new PharmacyCache();

		public static List<Pharmacy> GetDeepCopy(bool isShort=false) {
			return _pharmacyCache.GetDeepCopy(isShort);
		}

		public static Pharmacy GetFirstOrDefault(Func<Pharmacy,bool> match,bool isShort=false) {
			return _pharmacyCache.GetFirstOrDefault(match,isShort);
		}

		public static List<Pharmacy> GetWhere(Predicate<Pharmacy> match,bool isShort = false) {
			return _pharmacyCache.GetWhere(match,isShort);
		}

		///<summary>Refreshes the cache and returns it as a DataTable. This will refresh the ClientWeb's cache and the ServerWeb's cache.</summary>
		public static DataTable RefreshCache() {
			return GetTableFromCache(true);
		}

		///<summary>Fills the local cache with the passed in DataTable.</summary>
		public static void FillCacheFromTable(DataTable table) {
			Meth.NoCheckMiddleTierRole();
			_pharmacyCache.FillCacheFromTable(table);
		}

		///<summary>Always refreshes the ClientWeb's cache.</summary>
		public static DataTable GetTableFromCache(bool doRefreshCache) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				DataTable table=Meth.GetTable(MethodBase.GetCurrentMethod(),doRefreshCache);
				_pharmacyCache.FillCacheFromTable(table);
				return table;
			}
			return _pharmacyCache.GetTableFromCache(doRefreshCache);
		}		

		public static void ClearCache() {
			_pharmacyCache.ClearCache();
		}
		#endregion
		
		///<Summary>Gets one Pharmacy from the database.</Summary>
		public static Pharmacy GetOne(long pharmacyNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<Pharmacy>(MethodBase.GetCurrentMethod(),pharmacyNum);
			}
			return _pharmacyCache.GetRowsNow().Find(x => x.PharmacyNum==pharmacyNum);
		}

		///<summary>Gets all pharmacies ordered by StoreName from the database.</summary>
		public static List<Pharmacy> GetAllNoCache() {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<Pharmacy>>(MethodBase.GetCurrentMethod());
			}
			return Crud.PharmacyCrud.SelectMany("SELECT * FROM pharmacy ORDER BY StoreName");
		}

		///<summary></summary>
		public static long Insert(Pharmacy pharmacy){
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				pharmacy.PharmacyNum=Meth.GetLong(MethodBase.GetCurrentMethod(),pharmacy);
				return pharmacy.PharmacyNum;
			}
			Api.SetupLists.SetupListCalls.CheckDirect("pharmacy");
			return Crud.PharmacyCrud.Insert(pharmacy);
		}

		///<summary></summary>
		public static void Update(Pharmacy pharmacy){
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),pharmacy);
				return;
			}
			Api.SetupLists.SetupListCalls.CheckDirect("pharmacy");
			Crud.PharmacyCrud.Update(pharmacy);
		}

		///<summary></summary>
		public static void DeleteObject(long pharmacyNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),pharmacyNum);
				return;
			}
			if(Api.ApiRouting.IsRouted(Api.ApiArea.SetupLists)) {
				Api.SetupLists.ApiSetupRecords.DeletePharmacy(pharmacyNum);//with its links to clinics
				return;
			}
			Crud.PharmacyCrud.Delete(pharmacyNum);
		}

		///<summary>Saves the pharmacy with its links to clinics, all at once when Edit Pharmacy is saved. listPharmClinicsOld are the links the window loaded,
		///only those of clinics the user may see: the others stay. pharmacyOld is null for a new one.</summary>
		public static void SaveWithClinics(Pharmacy pharmacy,Pharmacy pharmacyOld,List<long> listClinicNums,List<PharmClinic> listPharmClinicsOld) {
			Meth.NoCheckMiddleTierRole();
			if(Api.ApiRouting.IsRouted(Api.ApiArea.SetupLists)) {
				Api.SetupLists.ApiSetupRecords.SavePharmacy(pharmacy,pharmacyOld,listClinicNums,listPharmClinicsOld.Select(x => x.ClinicNum).ToList());
				return;
			}
			if(pharmacyOld==null) {
				Insert(pharmacy);
			}
			else {
				Update(pharmacy);
			}
			List<PharmClinic> listPharmClinicsNew=new List<PharmClinic>();
			for(int i=0;i<listClinicNums.Count;i++) {
				//if it existed before, add it to the list, otherwise create a new link.
				listPharmClinicsNew.Add(listPharmClinicsOld.Find(x => x.ClinicNum==listClinicNums[i])??new PharmClinic(pharmacy.PharmacyNum,listClinicNums[i]));
			}
			PharmClinics.Sync(listPharmClinicsNew,listPharmClinicsOld);
		}

		public static string GetDescription(long PharmacyNum) {
			Meth.NoCheckMiddleTierRole();
			Pharmacy pharmacy=GetFirstOrDefault(x => x.PharmacyNum==PharmacyNum);
			return (pharmacy==null ? "" : pharmacy.StoreName);
		}

		public static List<long> GetChangedSincePharmacyNums(DateTime changedSince) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<long>>(MethodBase.GetCurrentMethod(),changedSince);
			}
			string command="SELECT PharmacyNum FROM pharmacy WHERE DateTStamp > "+POut.DateT(changedSince);
			DataTable dt=Db.GetTable(command);
			List<long> provnums = new List<long>(dt.Rows.Count);
			for(int i=0;i<dt.Rows.Count;i++) {
				provnums.Add(PIn.Long(dt.Rows[i]["PharmacyNum"].ToString()));
			}
			return provnums;
		}

		///<summary>Used along with GetChangedSincePharmacyNums</summary>
		public static List<Pharmacy> GetMultPharmacies(List<long> pharmacyNums) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<Pharmacy>>(MethodBase.GetCurrentMethod(),pharmacyNums);
			}
			string strPharmacyNums="";
			DataTable table;
			if(pharmacyNums.Count>0) {
				for(int i=0;i<pharmacyNums.Count;i++) {
					if(i>0) {
						strPharmacyNums+="OR ";
					}
					strPharmacyNums+="PharmacyNum='"+pharmacyNums[i].ToString()+"' ";
				}
				string command="SELECT * FROM pharmacy WHERE "+strPharmacyNums;
				table=Db.GetTable(command);
			}
			else {
				table=new DataTable();
			}
			Pharmacy[] multPharmacys=Crud.PharmacyCrud.TableToList(table).ToArray();
			List<Pharmacy> pharmacyList=new List<Pharmacy>(multPharmacys);
			return pharmacyList;
		}
		
		///<summary>Gets a list of Pharmacies for a given clinic based on PharmClinic links.</summary>
		///<param name="clinicNum">The primary key of the clinic.</param>
		public static List<Pharmacy> GetPharmaciesForClinic(long clinicNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<Pharmacy>>(MethodBase.GetCurrentMethod(),clinicNum);
			}
			string command="SELECT * "
				+"FROM pharmacy "
				+"WHERE PharmacyNum IN ("
					+"SELECT PharmacyNum "
					+"FROM pharmclinic "
					+"WHERE clinicNum = "+POut.Long(clinicNum)
				+") ORDER BY StoreName";
			return Crud.PharmacyCrud.SelectMany(command);
		}

		///<summary>Gets all Pharmacies from database. Returns empty list if not found.</summary>
		public static List<Pharmacy> GetPharmaciesForApi(int limit,int offset) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<Pharmacy>>(MethodBase.GetCurrentMethod(),limit,offset);
			}
			string command="SELECT * FROM pharmacy ";
			command+="ORDER BY PharmacyNum "//same fixed order each time
				+"LIMIT "+POut.Int(offset)+", "+POut.Int(limit);
			return Crud.PharmacyCrud.SelectMany(command);
		}


	}
}