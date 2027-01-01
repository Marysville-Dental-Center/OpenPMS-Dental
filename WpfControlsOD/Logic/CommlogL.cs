// MA-ROUTE-TASKS (docs/specs/api-tasks-commlog.md, section 7): the commlog entries the program records after something is done that cannot be undone, and those kept on
// this computer because they could not be saved (CommlogsKept), offered to their user in the Commlog window.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;

namespace OpenPmsDental {
	public static class CommlogL {
		///<summary>Tests only: answers a question in place of the message box.</summary>
		public static Func<string,bool>? FuncAskOverride { get; set; }
		///<summary>Tests only: shows the window in place of ShowDialog, and returns whether it was saved.</summary>
		public static Func<FrmCommItem,bool>? FuncShowOverride { get; set; }

		///<summary>As the other one, for one entry.</summary>
		public static bool TryRecord(Commlog commlog,CommlogOrigin commlogOrigin,string textNotMade,bool isTyped=false) {
			return TryRecord(new List<Commlog> { commlog },commlogOrigin,textNotMade,isTyped);
		}

		///<summary>Records what was just done and cannot be undone. A refusal of the OpenPMS API is shown after textNotMade (translated), which says what was done, and false is
		///returned. isTyped: a person typed what the entries say, so they are also kept on this computer and offered at the next sign-in.</summary>
		public static bool TryRecord(List<Commlog> listCommlogs,CommlogOrigin commlogOrigin,string textNotMade,bool isTyped=false) {
			try {
				Commlogs.InsertMany(listCommlogs,commlogOrigin);
				return true;
			}
			catch(ApiException ex) {
				string text=textNotMade+"\r\n"+SetupListsL.GetText(ex);
				if(isTyped && listCommlogs.All(x => CommlogsKept.ForCurrentUser().Keep(x))) {
					text+="\r\n"+Lans.g("FrmCommItem","It is kept on this computer and offered to you when you sign in here again.");
				}
				Tell(text);
				return false;
			}
		}

		private static void Tell(string text) {
			if(SetupListsL.ActionShowOverride!=null) {
				SetupListsL.ActionShowOverride(text);
			}
			else {
				MsgBox.Show(text);
			}
		}

		///<summary>Asks for each entry whether to open it now. No keeps it for the next sign-in, as an OpenPMS API that does not answer does.</summary>
		public static void Offer(CommlogsKept commlogsKept,List<CommlogKept> listKept) {
			try {
				OfferEach(commlogsKept,listKept);
			}
			catch(ApiException ex) {
				ApiLog.Write("Commlogs kept on this computer could not be offered: "+ex.ToLogLine());
			}
		}

		private static void OfferEach(CommlogsKept commlogsKept,List<CommlogKept> listKept) {
			foreach(CommlogKept commlogKept in listKept) {
				string name=commlogKept.PatNum==0 ? "" : Patients.GetLim(commlogKept.PatNum)?.GetNameLF()??"";
				if(!Ask(Lans.g("FrmCommItem","A commlog could not be saved when the program closed, and was kept on this computer:")+"\r\n"
					+(name=="" ? "" : name+", ")+commlogKept.CommDateTime.ToShortDateString()+" "+commlogKept.CommDateTime.ToShortTimeString()+"\r\n\r\n"
					+Lans.g("FrmCommItem","Open it now, to save it?")))
				{
					continue;
				}
				Commlog? commlog=commlogKept.CommlogNum==0 ? null : Commlogs.GetOne(commlogKept.CommlogNum);
				commlog??=new Commlog { IsNew=true,PatNum=commlogKept.PatNum,CommDateTime=commlogKept.CommDateTime,CommType=commlogKept.CommType,UserNum=Security.CurUser.UserNum };
				FrmCommItem frmCommItem=new FrmCommItem(commlog);
				frmCommItem.ShowKept(commlogKept);
				bool isSaved=Show(frmCommItem);
				if(!isSaved && !frmCommItem.IsFilled) {//it could not be opened, and said why: nobody saw the text, and nobody chose to throw it away
					Tell(Lans.g("FrmCommItem","The commlog could not be opened. It stays kept on this computer and is offered to you when you sign in here again."));
					continue;
				}
				if(isSaved || Ask(Lans.g("FrmCommItem","The commlog was not saved. Throw it away?"))) {
					commlogsKept.Delete(commlogKept);
				}
			}
		}

		private static bool Ask(string text) {
			return FuncAskOverride!=null ? FuncAskOverride(text) : MsgBox.Show(MsgBoxButtons.YesNo,text);
		}

		private static bool Show(FrmCommItem frmCommItem) {
			if(FuncShowOverride!=null) {
				return FuncShowOverride(frmCommItem);
			}
			frmCommItem.ShowDialog();
			return frmCommItem.IsDialogOK;
		}
	}
}
