// MA-ROUTE-FORMS (docs/specs/api-images-forms.md, 4.4): the patient's forms sent to the kiosk without opening them, by Patient Forms. Chosen once more after a send without an answer, they would stand
// in the kiosk twice: staff are asked whether they are the same ones, as the ledger's windows ask (EnteredAgain).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.ImagesArea;

namespace OpenPmsDental {
	///<summary>Of one window.</summary>
	public sealed class KioskSends {
		private readonly Func<string,bool> _funcAsk;
		///<summary>The last ones sent, when nobody knows whether they are there; sent again they have the same key, and are there once. Null otherwise.</summary>
		private List<Sheet>? _listSheetsUnanswered;
		private DateTime _dateTimeUnanswered;

		///<summary>funcAsk: a question with Yes and No; true for Yes.</summary>
		public KioskSends(Func<string,bool> funcAsk) {
			_funcAsk=funcAsk;
		}

		///<summary>New sheets of one patient. A refusal, or that no answer came, is shown.</summary>
		public void Send(List<Sheet> listSheets) {
			if(_listSheetsUnanswered!=null && AreAlike(_listSheetsUnanswered,listSheets) && _funcAsk(GetQuestion(listSheets))) {
				listSheets=_listSheetsUnanswered;
			}
			_listSheetsUnanswered=null;
			SetupListsL.TrySave(() => {
				try {
					SheetSaves.CreateMany(listSheets,isToKiosk:true,hasParameters:true);
				}
				catch(ApiException ex) when(ex.IsMaybeDone) {
					_listSheetsUnanswered=listSheets;
					_dateTimeUnanswered=DateTime.Now;
					throw;
				}
			});
		}

		private string GetQuestion(List<Sheet> listSheets) {
			return string.Format(Lans.g("FormPatientForms","Sent to the kiosk at {0}, without an answer: {1}."),_dateTimeUnanswered.ToShortTimeString(),string.Join(", ",listSheets.Select(x => x.Description)))+"\r\n\r\n"
				+Lans.g("FormPatientForms","Is it the same now? With Yes each form is in the kiosk once. With No another one is added.");
		}

		///<summary>The same forms for the same patient, in any order. When they were made is another time with each click.</summary>
		private static bool AreAlike(List<Sheet> listSheets1,List<Sheet> listSheets2) {
			static IEnumerable<(long,long,string)> Order(List<Sheet> listSheets) => listSheets.Select(x => (x.PatNum,x.SheetDefNum,x.Description??"")).OrderBy(x => x);
			return Order(listSheets1).SequenceEqual(Order(listSheets2));
		}
	}
}
