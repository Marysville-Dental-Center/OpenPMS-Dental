using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Reflection;
using System.Text;

namespace OpenPmsDentalBusiness{
	///<summary></summary>
	public class PayorTypes{
		///<summary></summary>
		public static List<PayorType> GetPatientData(long patNum){
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<PayorType>>(MethodBase.GetCurrentMethod(),patNum);
			}
			if(Api.PatientsArea.FamilyRows.IsOn()) {//PLAIN-READS
				return Api.PatientsArea.FamilyRows.GetPayorTypes(patNum);
			}
			string command="SELECT * FROM payortype WHERE PatNum = "+POut.Long(patNum)+" ORDER BY DateStart";
			return Crud.PayorTypeCrud.SelectMany(command);
		}

		///<summary>This will return "SopCode - Description" or empty string if the patient does not have a payor type entered.</summary>
		public static string GetCurrentDescription(long patNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetString(MethodBase.GetCurrentMethod(),patNum);
			}
			return GetDescription(GetCurrentType(patNum));
		}

		///<summary>"SopCode - Description"; "" for null.</summary>
		public static string GetDescription(PayorType payorType) {
			Meth.NoCheckMiddleTierRole();
			if(payorType==null) {
				return "";
			}
			return payorType.SopCode+" - "+Sops.GetDescriptionFromCode(payorType.SopCode);
		}

		///<summary>Gets most recent PayorType for a patient.</summary>
		public static PayorType GetCurrentType(long patNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<PayorType>(MethodBase.GetCurrentMethod(),patNum);
			}
			if(Api.PatientsArea.FamilyRows.IsOn()) {//PLAIN-READS
				return Api.PatientsArea.FamilyRows.GetPayorTypes(patNum).LastOrDefault();
			}
			string command=DbHelper.LimitOrderBy("SELECT * FROM payortype WHERE PatNum="+POut.Long(patNum)+" ORDER BY DateStart DESC",1);
			return Crud.PayorTypeCrud.SelectOne(command);
		}

		///<summary>Gets one PayorType from the db.</summary>
		public static PayorType GetOne(long payorTypeNum){
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT){
				return Meth.GetObject<PayorType>(MethodBase.GetCurrentMethod(),payorTypeNum);
			}
			return Crud.PayorTypeCrud.SelectOne(payorTypeNum);
		}

		///<summary></summary>
		public static long Insert(PayorType payorType){
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT){
				payorType.PayorTypeNum=Meth.GetLong(MethodBase.GetCurrentMethod(),payorType);
				return payorType.PayorTypeNum;
			}
			if(Api.PatientsArea.PatientCalls.IsRouted()) {//MA-ROUTE-PAT
				return Api.PatientsArea.PatientCalls.Rows<PayorType>().Insert(payorType);
			}
			return Crud.PayorTypeCrud.Insert(payorType);
		}

		///<summary>payorTypeOld: as the window read it. Through the OpenPMS API only what differs from it is saved, and ApiFieldsChangedException when somebody else changed the same since.</summary>
		public static void Update(PayorType payorType,PayorType payorTypeOld){
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT){
				Meth.GetVoid(MethodBase.GetCurrentMethod(),payorType,payorTypeOld);
				return;
			}
			if(Api.PatientsArea.PatientCalls.IsRouted()) {//MA-ROUTE-PAT
				Api.Rows.ChangedFields.SaveRow(payorType,payorTypeOld,"payor type");
				return;
			}
			Crud.PayorTypeCrud.Update(payorType);
		}

		///<summary></summary>
		public static void Delete(long payorTypeNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),payorTypeNum);
				return;
			}
			if(Api.PatientsArea.PatientCalls.IsRouted()) {//MA-ROUTE-PAT
				Api.PatientsArea.PatientCalls.Rows<PayorType>().Delete(new PayorType { PayorTypeNum=payorTypeNum });
				return;
			}
			string command= "DELETE FROM payortype WHERE PayorTypeNum = "+POut.Long(payorTypeNum);
			Db.NonQ(command);
		}
	}
}