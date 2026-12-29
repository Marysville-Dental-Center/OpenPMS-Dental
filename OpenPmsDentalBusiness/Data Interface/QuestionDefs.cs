using System;
using System.Collections;
using System.Data;
using System.Diagnostics;
using System.Reflection;
using System.Linq;
using OpenPmsDentalBusiness.Api.Rows;

namespace OpenPmsDentalBusiness {
	///<summary></summary>
	public class QuestionDefs {
		///<summary>Gets a list of all QuestionDefs.</summary>
		public static QuestionDef[] Refresh() {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<QuestionDef[]>(MethodBase.GetCurrentMethod());
			}
			if(Api.ApiRouting.IsReadRouted(Api.ApiArea.SetupLists)) {//READS-SETUP
				return ApiRows.List<QuestionDef>().OrderBy(x => x.ItemOrder).ToArray();
			}
			string command="SELECT * FROM questiondef ORDER BY ItemOrder";
			return Crud.QuestionDefCrud.SelectMany(command).ToArray();
		}

		///<summary></summary>
		public static void Update(QuestionDef def,QuestionDef defOld) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),def,defOld);
				return;
			}
			if(Api.ApiRouting.IsRouted(Api.ApiArea.SetupLists)) {
				Api.Rows.ApiRows.Update(def,defOld);
				return;
			}
			Crud.QuestionDefCrud.Update(def);
		}

		///<summary></summary>
		public static long Insert(QuestionDef def) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				def.QuestionDefNum=Meth.GetLong(MethodBase.GetCurrentMethod(),def);
				return def.QuestionDefNum;
			}
			if(Api.ApiRouting.IsRouted(Api.ApiArea.SetupLists)) {
				return Api.Rows.ApiRows.Insert(def);
			}
			return Crud.QuestionDefCrud.Insert(def);
		}

		///<summary>Ok to delete whenever, because no patients are tied to this table by any dependencies.</summary>
		public static void Delete(QuestionDef def) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),def);
				return;
			}
			if(Api.ApiRouting.IsRouted(Api.ApiArea.SetupLists)) {
				Api.Rows.ApiRows.Delete(def);
				return;
			}
			string command="DELETE FROM questiondef WHERE QuestionDefNum ="+POut.Long(def.QuestionDefNum);
			Db.NonQ(command);
		}



		///<summary>Moves the selected item up in the list.</summary>
		public static void MoveUp(int selected,QuestionDef[] List){
			Meth.NoCheckMiddleTierRole();
			if(selected<0) {
				throw new ApplicationException(Lans.g("QuestionDefs","Please select an item first."));
			}
			if(selected==0) {//already at top
				return;
			}
			if(selected>List.Length-1){
				throw new ApplicationException(Lans.g("QuestionDefs","Invalid selection."));
			}
			if(Api.ApiRouting.IsRouted(Api.ApiArea.SetupLists)) {
				Api.SetupLists.SetupListsApi.Reorder(Api.ApiOperations.ReorderQuestionDefs,"QuestionDefNum","ItemOrder",Api.SetupLists.SetupListsApi.Moved(List,selected,isUp:true),
					x => x.QuestionDefNum,x => x.ItemOrder,(x,place) => x.ItemOrder=place);
				return;
			}
			SetOrder(selected-1,List[selected].ItemOrder,List);
			SetOrder(selected,List[selected].ItemOrder-1,List);
		}

		///<summary></summary>
		public static void MoveDown(int selected,QuestionDef[] List) {
			Meth.NoCheckMiddleTierRole();
			if(selected<0) {
				throw new ApplicationException(Lans.g("QuestionDefs","Please select an item first."));
			}
			if(selected==List.Length-1){//already at bottom
				return;
			}
			if(selected>List.Length-1) {
				throw new ApplicationException(Lans.g("QuestionDefs","Invalid selection."));
			}
			if(Api.ApiRouting.IsRouted(Api.ApiArea.SetupLists)) {
				Api.SetupLists.SetupListsApi.Reorder(Api.ApiOperations.ReorderQuestionDefs,"QuestionDefNum","ItemOrder",Api.SetupLists.SetupListsApi.Moved(List,selected,isUp:false),
					x => x.QuestionDefNum,x => x.ItemOrder,(x,place) => x.ItemOrder=place);
				return;
			}
			SetOrder(selected+1,List[selected].ItemOrder,List);
			SetOrder(selected,List[selected].ItemOrder+1,List);
			//selected+=1;
		}

		///<summary>Used by MoveUp and MoveDown.</summary>
		private static void SetOrder(int mySelNum,int myItemOrder,QuestionDef[] List) {
			Meth.NoCheckMiddleTierRole();
			QuestionDef temp=List[mySelNum];
			temp.ItemOrder=myItemOrder;
			QuestionDefs.Update(temp,temp);
		}
	}
	
}










