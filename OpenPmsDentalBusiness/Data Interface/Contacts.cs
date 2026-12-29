using System;
using System.Collections;
using System.Data;
using System.Reflection;
using System.Collections.Generic;
using System.Linq;
using OpenPmsDentalBusiness.Api.Rows;

namespace OpenPmsDentalBusiness{
	///<summary></summary>
	public class Contacts{
		//<summary></summary>
		//public static Contact[] List;//for one category only. Not refreshed with local data

		///<summary></summary>
		public static List<Contact> Refresh(long category) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<Contact>>(MethodBase.GetCurrentMethod(),category);
			}
			if(Api.ApiRouting.IsReadRouted(Api.ApiArea.SetupLists)) {//READS-SETUP
				return ApiRows.List<Contact>().Where(x => x.Category==category).OrderBy(x => x.LName,DatabaseText.Comparer).ToList();
			}
			string command="SELECT * from contact WHERE category = '"+POut.Long(category)+"'"
				+" ORDER BY LName";
			return Crud.ContactCrud.SelectMany(command);
		}

		///<summary></summary>
		public static long Insert(Contact contact) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				contact.ContactNum=Meth.GetLong(MethodBase.GetCurrentMethod(),contact);
				return contact.ContactNum;
			}
			if(Api.ApiRouting.IsRouted(Api.ApiArea.SetupLists)) {
				return Api.Rows.ApiRows.Insert(contact);
			}
			return Crud.ContactCrud.Insert(contact);
		}

		///<summary>contactOld is the row as the window loaded it: a routed save (MA-ROUTE-1) is refused when someone else changed it since.</summary>
		public static void Update(Contact contact,Contact contactOld){
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),contact,contactOld);
				return;
			}
			if(Api.ApiRouting.IsRouted(Api.ApiArea.SetupLists)) {
				Api.Rows.ApiRows.Update(contact,contactOld);
				return;
			}
			Crud.ContactCrud.Update(contact);
		}

		///<summary></summary>
		public static void Delete(Contact contact){
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),contact);
				return;
			}
			if(Api.ApiRouting.IsRouted(Api.ApiArea.SetupLists)) {
				Api.Rows.ApiRows.Delete(contact);
				return;
			}
			string command = "DELETE FROM contact WHERE contactnum = '"+POut.String(contact.ContactNum.ToString())+"'";
			Db.NonQ(command);
		}
	}

	
}