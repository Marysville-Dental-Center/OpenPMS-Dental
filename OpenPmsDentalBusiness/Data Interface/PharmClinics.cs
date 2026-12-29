using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Reflection;
using System.Text;
using OpenPmsDentalBusiness.Api.Rows;

namespace OpenPmsDentalBusiness{
	///<summary></summary>
	public class PharmClinics{
		#region Get Methods
		///<summary>Gets one PharmClinic from the db.</summary>
		///<param name="pharmClinicNum">The primary key for the object that will be retrieved.</param>
		public static PharmClinic GetOne(long pharmClinicNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<PharmClinic>(MethodBase.GetCurrentMethod(),pharmClinicNum);
			}
			return Crud.PharmClinicCrud.SelectOne(pharmClinicNum);
		}

		///<summary>Gets a list of PharmClinics for a given pharmacy</summary>
		///<param name="pharmacyNum">The primary key of the pharmacy.</param>
		public static List<PharmClinic> GetPharmClinicsForPharmacy(long pharmacyNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<PharmClinic>>(MethodBase.GetCurrentMethod(),pharmacyNum);
			}
			if(Api.ApiRouting.IsReadRouted(Api.ApiArea.SetupLists)) {//READS-SETUP
				return ApiRows.List(new PharmClinicFilter { PharmacyNum=pharmacyNum });
			}
			string command="SELECT * FROM pharmclinic WHERE PharmacyNum = "+POut.Long(pharmacyNum);
			return Crud.PharmClinicCrud.SelectMany(command);
		}

		///<summary>Gets a pharmclinic for a specific clinic and pharmacy pair. Can return null.</summary>
		///<param name="pharmacyNum">The primary key of the pharmacy.</param>
		///<param name="clinicNum">The primary key of the clinic.</param>
		public static PharmClinic GetOneForPharmacyAndClinic(long pharmacyNum,long clinicNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<PharmClinic>(MethodBase.GetCurrentMethod(),pharmacyNum,clinicNum);
			}
			if(Api.ApiRouting.IsReadRouted(Api.ApiArea.SetupLists)) {//READS-SETUP
				return ApiRows.List(new PharmClinicFilter { PharmacyNum=pharmacyNum,ClinicNum=clinicNum }).FirstOrDefault();
			}
			string command = "SELECT * FROM pharmclinic WHERE PharmacyNum = "+POut.Long(pharmacyNum)+" AND ClinicNum = "+POut.Long(clinicNum);
			return Crud.PharmClinicCrud.SelectOne(command);
		}
		
		///<summary>Gets a list of PharmClinics for given list of pharmacyNums</summary>
		public static List<PharmClinic> GetPharmClinicsForPharmacies(List<long> listPharmacyNums) {
			if(listPharmacyNums.Count==0) {
				return new List<PharmClinic>();
			}
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<PharmClinic>>(MethodBase.GetCurrentMethod(),listPharmacyNums);
			}
			if(Api.ApiRouting.IsReadRouted(Api.ApiArea.SetupLists)) {//READS-SETUP
				return ApiRows.List<PharmClinic>().Where(x => listPharmacyNums.Contains(x.PharmacyNum)).ToList();
			}
			string command="SELECT * FROM pharmclinic WHERE PharmacyNum IN ("+String.Join(",",listPharmacyNums)+")";
			return Crud.PharmClinicCrud.SelectMany(command);
		}
		#endregion

		#region Insert
		///<summary></summary>
		///<param name="pharmClinic">The PharmClinic to insert.</param>
		public static long Insert(PharmClinic pharmClinic){
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT){
				pharmClinic.PharmClinicNum=Meth.GetLong(MethodBase.GetCurrentMethod(),pharmClinic);
				return pharmClinic.PharmClinicNum;
			}
			if(Api.ApiRouting.IsRouted(Api.ApiArea.SetupLists)) {
				return Api.Rows.ApiRows.Insert(pharmClinic);//a link that is there already is answered
			}
			return Crud.PharmClinicCrud.Insert(pharmClinic);
		}

		#endregion

		#region Update
		///<summary>Updates a single pharmclinic object.</summary>
		///<param name="pharmClinic">The PharmClinic to update.</param>
		public static void Update(PharmClinic pharmClinic){
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT){
				Meth.GetVoid(MethodBase.GetCurrentMethod(),pharmClinic);
				return;
			}
			Api.SetupLists.SetupListCalls.CheckDirect("pharmclinic");
			Crud.PharmClinicCrud.Update(pharmClinic);
		}

		///<summary>Takes two lists of makes the appropriate database changes.</summary>
		///<param name="listPharmClinicsNew">The new list of PharmClinic objects.</param>
		///<param name="listPharmClinicsOld">The old list of PharmClinic objects.</param>
		public static void Sync(List<PharmClinic> listPharmClinicsNew,List<PharmClinic> listPharmClinicsOld) {
			if(listPharmClinicsOld.Count==0 && listPharmClinicsNew.Count==0) {//No need to send to middle tier.
				return;
			}
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),listPharmClinicsNew,listPharmClinicsOld);
				return;
			}
			Api.SetupLists.SetupListCalls.CheckDirect("pharmclinic");
			Crud.PharmClinicCrud.Sync(listPharmClinicsNew,listPharmClinicsOld);
		}

			#endregion

		#region Delete
		///<summary></summary>
		public static void Delete(long pharmClinicNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),pharmClinicNum);
				return;
			}
			Api.SetupLists.SetupListCalls.CheckDirect("pharmclinic");
			Crud.PharmClinicCrud.Delete(pharmClinicNum);
		}
		#endregion
	}
}