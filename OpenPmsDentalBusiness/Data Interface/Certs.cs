using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Reflection;
using System.Text;

namespace OpenPmsDentalBusiness{
	///<summary></summary>
	public class Certs{	
		//Only pull out the methods below as you need them.  Otherwise, leave them commented out.
		#region Methods - Get
		/////<summary></summary>
		//public static List<Cert> Refresh(long patNum){
		//	if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
		//		return Meth.GetObject<List<Cert>>(MethodBase.GetCurrentMethod(),patNum);
		//	}
		//	string command="SELECT * FROM cert WHERE PatNum = "+POut.Long(patNum);
		//	return Crud.CertCrud.SelectMany(command);
		//}

		///<summary>Gets all Certs.</summary>
		public static List<Cert> GetAll(bool showHidden) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<Cert>>(MethodBase.GetCurrentMethod(),showHidden);
			}
			if(Api.ApiRouting.IsReadRouted(Api.ApiArea.SetupLists)) {//READS-SETUP: a small list, read whole
				return Api.Rows.ApiRows.List<Cert>().Where(x => showHidden || !x.IsHidden).OrderBy(x => x.ItemOrder).ThenBy(x => x.CertNum).ToList();
			}
			string command="SELECT * FROM cert";
			if(!showHidden) {
				command+=" WHERE IsHidden=0";
			}
			command+=" ORDER BY ItemOrder";
			return Crud.CertCrud.SelectMany(command);
		}

		public static List<Cert> GetAllForCategory(long categoryNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<Cert>>(MethodBase.GetCurrentMethod(),categoryNum);
			}
			if(Api.ApiRouting.IsReadRouted(Api.ApiArea.SetupLists)) {//READS-SETUP: a small list, read whole
				return Api.Rows.ApiRows.List<Cert>().Where(x => x.CertCategoryNum==categoryNum).OrderBy(x => x.ItemOrder).ThenBy(x => x.CertNum).ToList();
			}
			string command="SELECT * FROM cert WHERE CertCategoryNum="+POut.Long(categoryNum);
			command+=" ORDER BY ItemOrder";
			return Crud.CertCrud.SelectMany(command);
		}
		
		///<summary>Gets one Cert from the db.</summary>
		public static Cert GetOne(long certNum){
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT){
				return Meth.GetObject<Cert>(MethodBase.GetCurrentMethod(),certNum);
			}
			if(Api.ApiRouting.IsReadRouted(Api.ApiArea.SetupLists)) {//READS-SETUP
				return Api.Rows.ApiRows.Get<Cert>(certNum);
			}
			return Crud.CertCrud.SelectOne(certNum);
		}
		#endregion Methods - Get

		#region Methods - Modify
		///<summary></summary>
		public static long Insert(Cert cert){
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT){
				cert.CertNum=Meth.GetLong(MethodBase.GetCurrentMethod(),cert);
				return cert.CertNum;
			}
			if(Api.ApiRouting.IsRouted(Api.ApiArea.SetupLists)) {
				return Api.Rows.ApiRows.Insert(cert);
			}
			return Crud.CertCrud.Insert(cert);
		}
		///<summary>certOld is the row as the window loaded it: a routed save (MA-ROUTE-1) is refused when someone else changed it since.</summary>
		public static void Update(Cert cert,Cert certOld){
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT){
				Meth.GetVoid(MethodBase.GetCurrentMethod(),cert,certOld);
				return;
			}
			if(Api.ApiRouting.IsRouted(Api.ApiArea.SetupLists)) {
				Api.Rows.ApiRows.Update(cert,certOld);
				return;
			}
			Crud.CertCrud.Update(cert);
		}
		///<summary></summary>
		public static void Delete(long certNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),certNum);
				return;
			}
			if(Api.ApiRouting.IsRouted(Api.ApiArea.SetupLists)) {
				try {
					Api.Rows.ApiRows.Delete(new Cert { CertNum=certNum });
				}
				catch(Api.ApiInUseException ex) {
					throw new Api.ApiException(ex.OperationId,ex.Status,ex.Code,ex.RequestId,
						Lans.g("FormCertificationEdit","Certificiation is still in use, remove Certification from all applicable employees first."),null,ex);
				}
				return;
			}
			Crud.CertCrud.Delete(certNum);
		}

		///<summary>Saves the order of a category's certifications: the place of each in the list, which is every certification of the category in order.
		///</summary>
		public static void SetOrder(List<Cert> listCerts) {
			Meth.NoCheckMiddleTierRole();
			List<Cert> listCertsMoved=new List<Cert>();
			for(int i=0;i<listCerts.Count;i++) {
				if(listCerts[i].ItemOrder!=i) {
					listCertsMoved.Add(listCerts[i]);
				}
			}
			if(listCertsMoved.Count==0) {
				return;
			}
			if(Api.ApiRouting.IsRouted(Api.ApiArea.SetupLists)) {
				Api.SetupLists.ApiSetupRecords.ReorderCerts(listCerts);
				return;
			}
			for(int i=0;i<listCerts.Count;i++) {
				if(listCertsMoved.Contains(listCerts[i])) {
					Cert certOld=listCerts[i].Copy();
					listCerts[i].ItemOrder=i;
					Update(listCerts[i],certOld);
				}
			}
		}
		#endregion Methods - Modify
		



	}
}