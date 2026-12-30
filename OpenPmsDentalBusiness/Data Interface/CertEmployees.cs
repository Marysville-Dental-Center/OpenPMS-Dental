using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Reflection;
using System.Text;

namespace OpenPmsDentalBusiness{
	///<summary></summary>
	public class CertEmployees{
		
		//Only pull out the methods below as you need them.  Otherwise, leave them commented out.
		#region Methods - Get
		///<summary>Gets all CertEmployees.</summary>
		public static List<CertEmployee> GetAll() {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<CertEmployee>>(MethodBase.GetCurrentMethod());
			}
			if(Api.ApiRouting.IsReadRouted(Api.ApiArea.SetupLists)) {//READS-SETUP
				return Read(new Api.Rows.CertEmployeeFilter());
			}
			string command="SELECT * FROM certemployee";
			return Crud.CertEmployeeCrud.SelectMany(command);
		}

		///<summary>Gets all CertEmployees for one employee.</summary>
		public static List<CertEmployee> GetAllForEmployee(long employeeNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<CertEmployee>>(MethodBase.GetCurrentMethod(),employeeNum);
			}
			if(Api.ApiRouting.IsReadRouted(Api.ApiArea.SetupLists)) {//READS-SETUP
				return employeeNum<=0 ? new List<CertEmployee>() : Read(new Api.Rows.CertEmployeeFilter { EmployeeNum=employeeNum });
			}
			string command="SELECT * FROM certemployee WHERE EmployeeNum = "+POut.Long(employeeNum);
			return Crud.CertEmployeeCrud.SelectMany(command);
		}

		///<summary>Gets all CertEmployees for one Cert.</summary>
		public static List<CertEmployee> GetAllForCert(long certNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<CertEmployee>>(MethodBase.GetCurrentMethod(),certNum);
			}
			if(Api.ApiRouting.IsReadRouted(Api.ApiArea.SetupLists)) {//READS-SETUP
				return certNum<=0 ? new List<CertEmployee>() : Read(new Api.Rows.CertEmployeeFilter { CertNum=certNum });
			}
			string command="SELECT * FROM certemployee WHERE CertNum = "+POut.Long(certNum);
			return Crud.CertEmployeeCrud.SelectMany(command);
		}

		private static List<CertEmployee> Read(Api.Rows.CertEmployeeFilter certEmployeeFilter) {
			return Api.Rows.ApiRows.List(certEmployeeFilter).OrderBy(x => x.CertEmployeeNum).ToList();
		}

		///<summary>Null when the employee has none of this certification.</summary>
		public static CertEmployee GetOne(long certNum,long employeeNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<CertEmployee>(MethodBase.GetCurrentMethod(),certNum,employeeNum);
			}
			if(Api.ApiRouting.IsReadRouted(Api.ApiArea.SetupLists)) {//READS-SETUP
				return certNum<=0 || employeeNum<=0 ? null : Read(new Api.Rows.CertEmployeeFilter { CertNum=certNum,EmployeeNum=employeeNum }).FirstOrDefault();
			}
			string command="SELECT * FROM certemployee WHERE CertNum = "+POut.Long(certNum)+" AND EmployeeNum = "+POut.Long(employeeNum);
			return Crud.CertEmployeeCrud.SelectOne(command);
		}
		///<summary></summary>
		//public static List<CertEmployee> Refresh(long patNum){
		//	if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
		//		return Meth.GetObject<List<CertEmployee>>(MethodBase.GetCurrentMethod(),patNum);
		//	}
		//	string command="SELECT * FROM certemployee WHERE PatNum = "+POut.Long(patNum);
		//	return Crud.CertEmployeeCrud.SelectMany(command);
		//}
		
		/////<summary>Gets one CertEmployee from the db.</summary>
		//public static CertEmployee GetOne(long certEmployeeNum){
		//	if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT){
		//		return Meth.GetObject<CertEmployee>(MethodBase.GetCurrentMethod(),certEmployeeNum);
		//	}
		//	return Crud.CertEmployeeCrud.SelectOne(certEmployeeNum);
		//}
		#endregion Methods - Get

		#region Methods - Modify
		///<summary></summary>
		public static long Insert(CertEmployee certEmployee){
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT){
				certEmployee.CertEmployeeNum=Meth.GetLong(MethodBase.GetCurrentMethod(),certEmployee);
				return certEmployee.CertEmployeeNum;
			}
			if(Api.ApiRouting.IsRouted(Api.ApiArea.SetupLists)) {
				return Api.Rows.ApiRows.Insert(certEmployee);
			}
			return Crud.CertEmployeeCrud.Insert(certEmployee);
		}

		///<summary>certEmployeeOld is the row as the window loaded it: a routed save (MA-ROUTE-1) is refused when someone else changed it since.</summary>
		public static void Update(CertEmployee certEmployee,CertEmployee certEmployeeOld){
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT){
				Meth.GetVoid(MethodBase.GetCurrentMethod(),certEmployee,certEmployeeOld);
				return;
			}
			if(Api.ApiRouting.IsRouted(Api.ApiArea.SetupLists)) {
				//The user who saves it is the API's to write (UserNum), as Update does here for every save.
				CertEmployee certEmployeeSent=certEmployee.Copy();
				certEmployeeSent.UserNum=certEmployeeOld.UserNum;
				Api.Rows.ApiRows.Update(certEmployeeSent,certEmployeeOld);
				return;
			}
			Crud.CertEmployeeCrud.Update(certEmployee);
		}

		///<summary></summary>
		public static void Delete(long certEmployeeNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),certEmployeeNum);
				return;
			}
			if(Api.ApiRouting.IsRouted(Api.ApiArea.SetupLists)) {
				Api.Rows.ApiRows.Delete(new CertEmployee { CertEmployeeNum=certEmployeeNum });
				return;
			}
			Crud.CertEmployeeCrud.Delete(certEmployeeNum);
		}
		#endregion Methods - Modify
		



	}
}