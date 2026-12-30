using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Data;
using System.Reflection;
using System.Text.RegularExpressions;

namespace OpenPmsDentalBusiness{
	///<summary></summary>
	public class FormPats{
		///<summary></summary>
		public static long Insert(FormPat formPat) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				formPat.FormPatNum=Meth.GetLong(MethodBase.GetCurrentMethod(),formPat);
				return formPat.FormPatNum;
			}
			Api.PatientsArea.PatientCalls.CheckDirect("A new questionnaire");//MA-ROUTE-PAT
			return Crud.FormPatCrud.Insert(formPat);
		}

		public static FormPat GetOne(long formPatNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<FormPat>(MethodBase.GetCurrentMethod(),formPatNum);
			}
			if(Api.ApiRouting.IsReadRouted(Api.ApiArea.Clinical)) {//READS-CLINICAL
				FormPat formPatRead=Api.Rows.ApiRows.Get<FormPat>(formPatNum);
				if(formPatRead!=null) {
					formPatRead.QuestionList=Api.Rows.ApiRows.List(new Api.Rows.QuestionFilter { PatNum=formPatRead.PatNum }).FindAll(x => x.FormPatNum==formPatNum)
						.OrderBy(x => x.ItemOrder).ThenBy(x => x.QuestionNum).ToList();
				}
				return formPatRead;
			}
			string command= "SELECT * FROM formpat WHERE FormPatNum="+POut.Long(formPatNum);
			FormPat formpat=Crud.FormPatCrud.SelectOne(formPatNum);
			if(formpat==null){
				return null;//should never happen.
			}
			command="SELECT * FROM question WHERE FormPatNum="+POut.Long(formPatNum)+" ORDER BY ItemOrder,QuestionNum";
			formpat.QuestionList=Crud.QuestionCrud.SelectMany(command);
			return formpat;
		}

		///<summary></summary>
		public static void Delete(long formPatNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),formPatNum);
				return;
			}
			if(Api.PatientsArea.PatientCalls.IsRouted()) {//MA-ROUTE-PAT: its answers go with it
				Api.PatientsArea.PatientCalls.Rows<FormPat>().Delete(new FormPat { FormPatNum=formPatNum });
				return;
			}
			string command="DELETE FROM formpat WHERE FormPatNum="+POut.Long(formPatNum);
			Db.NonQ(command);
			command="DELETE FROM question WHERE FormPatNum="+POut.Long(formPatNum);
			Db.NonQ(command);
		}
	}

}