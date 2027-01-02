// READS-FORMS (docs/port-notes/READS-FORMS.md): a sheet or an eForm as it is stored now, for a window that opens it; and a sheet or label that a window makes: filled from the
// records, and why it is not when the OpenPMS API gives no answer or refuses.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.ImagesArea;
using MedLab=OpenPmsDentalBusiness.MedLab;

namespace OpenPmsDental {
	public static partial class FormOpenL {
		///<summary>With its fields. False, having said why, when somebody else deleted it from the database or when there is no answer.</summary>
		public static bool TryGetSheet(long sheetNum,[NotNullWhen(true)] out Sheet? sheet) {
			return TryGetSheet(sheetNum,out sheet,out _);
		}

		///<summary>isGone: it was deleted.</summary>
		public static bool TryGetSheet(long sheetNum,[NotNullWhen(true)] out Sheet? sheet,out bool isGone) {
			Sheet? sheetRead=null;
			bool isRead=TryReadStored(() => sheetRead=Sheets.GetSheet(sheetNum));
			sheet=sheetRead;
			isGone=isRead && sheet==null;
			return isRead && IsThere(sheet!=null);
		}

		///<summary>With its fields. False, having said why, when somebody else deleted it or when there is no answer.</summary>
		public static bool TryGetEForm(long eFormNum,[NotNullWhen(true)] out EForm? eForm) {
			EForm? eFormRead=null;
			bool isRead=TryReadStored(() => eFormRead=EForms.GetEForm(eFormNum));
			eForm=eFormRead;
			return isRead && IsThere(eForm!=null);
		}

		private static bool IsThere(bool isThere) {
			if(!isThere) {
				SetupListsL.Tell(Lans.g("FormOpenL","This form was deleted by someone else."));
			}
			return isThere;
		}

		///<summary>What is read before a form is opened. False, having said why, when there is no answer, or when it was cancelled.</summary>
		public static bool TryReadStored(Action actionRead) {
			bool isRead=TryRead(actionRead,out ApiException? apiException);
			if(apiException!=null) {
				SetupListsL.ShowRefusal(apiException);
			}
			return isRead;
		}

		///<summary>As SheetFiller.FillFields: for each new sheet and label that a window opens or prints. False when it is not filled: then nothing is opened or printed. Why was shown, or goes into formsLeftOut.
		///Read from the database, it is always true.</summary>
		///<param name="refAttachProvNum">Of a referral slip: the provider of the referral.</param>
		///<param name="formsLeftOut">Of several in a row, whose reasons are shown together at the end (FormsLeftOut.Show).</param>
		///<param name="name">With formsLeftOut: whose form it is, for staff.</param>
		public static bool TryFill(Sheet sheet,MedLab? medLab=null,StaticTextData? staticTextData=null,long refAttachProvNum=0,FormsLeftOut? formsLeftOut=null,string name="") {
			if(TryRead(() => SheetFiller.FillFields(sheet,medLab:medLab,staticTextData:staticTextData,refAttachProvNum:refAttachProvNum),out ApiException? apiException)) {
				return true;
			}
			if(formsLeftOut!=null) {
				formsLeftOut.Add(name,apiException==null ? "" : SetupListsL.GetText(apiException));
			}
			else {
				TellNotFilled(apiException);
			}
			return false;
		}

		///<summary>SHEET-FIT: whose names are on the sheets of one print where one has no room, under one progress window when it goes through the API. When there is no answer, or it was cancelled, the others are not asked for either
		///(SheetPeople.IsUnknown): no name is shortened then.</summary>
		public static void ReadPeople(List<Sheet> listSheets) {
			if(listSheets.Count==0) {
				return;
			}
			SheetPeople?[] arrayPeople=new SheetPeople?[listSheets.Count];
			bool isCancelled=false;//only ever set on this thread, and read on the other
			if(!TryRead(() => {
				for(int i=0;i<listSheets.Count && !System.Threading.Volatile.Read(ref isCancelled);i++) {
					arrayPeople[i]=SheetPeople.Read(listSheets[i]);
				}
			},out ApiException? apiException))
			{
				System.Threading.Volatile.Write(ref isCancelled,true);
				if(apiException!=null) {
					ApiLog.Write("The names on a sheet are not shortened: "+apiException.ToLogLine());
				}
			}
			for(int i=0;i<listSheets.Count;i++) {
				listSheets[i].People=arrayPeople[i]??new SheetPeople { IsUnknown=true };
			}
		}

		///<summary>A new sheet with the answers of an earlier one, as Sheets.PreFillSheetFromPreviousAndDatabase. False, having said why, when it is not filled.</summary>
		public static bool TryPreFill(SheetDef sheetDef,Sheet sheetFrom,[NotNullWhen(true)] out Sheet? sheet) {
			Sheet? sheetFilled=null;
			bool isFilled=TryRead(() => sheetFilled=Sheets.PreFillSheetFromPreviousAndDatabase(sheetDef,sheetFrom),out ApiException? apiException);
			sheet=sheetFilled;
			TellNotFilled(apiException);
			return isFilled && sheet!=null;
		}

		///<summary>A new eForm, as EFormFiller.TranslateAndFill. False, having said why, when it is not filled: then nothing is opened.</summary>
		///<param name="langIso3">The patient's language; the API knows it itself.</param>
		public static bool TryFill(EForm eForm,string langIso3) {
			bool isFilled=TryRead(() => EFormFiller.TranslateAndFill(eForm,langIso3),out ApiException? apiException);
			TellNotFilled(apiException);
			return isFilled;
		}

		private static void TellNotFilled(ApiException? apiException) {
			if(apiException!=null) {
				SetupListsL.Tell(Lans.g("FormOpenL","The form cannot be filled now.")+"\r\n"+SetupListsL.GetText(apiException));
			}
		}

		///<summary>Through the API off the window's thread, under the progress window. False when there is no answer (apiException), or when it was cancelled (null).</summary>
		private static bool TryRead(Action actionRead,out ApiException? apiException) {
			apiException=null;
			if(!ImageFiles.IsOn) {
				actionRead();
				return true;
			}
			ApiException? apiExceptionRead=null;
			ProgressWin progressWin=new ProgressWin();
			progressWin.ActionMain=() => {
				try {
					actionRead();
				}
				catch(ApiException ex) {
					apiExceptionRead=ex;
				}
			};
			progressWin.ShowDialog();
			apiException=apiExceptionRead;
			return apiException==null && !progressWin.IsCancelled;
		}
	}

	///<summary>Those of several forms in a row that could not be filled.</summary>
	public sealed class FormsLeftOut {
		private const int COUNT_NAMED=10;
		private readonly List<(string name,string text)> _listForms=new List<(string name,string text)>();

		public int Count => _listForms.Count;
		///<summary>Each once.</summary>
		public string Reasons => string.Join("\r\n",_listForms.Select(x => x.text).Where(x => x!="").Distinct());

		///<summary>text: why, translated; "" when it was cancelled.</summary>
		public void Add(string name,string text) {
			_listForms.Add((name,text));
		}

		///<summary>One message for all of them, with whose they are; none when each was filled.</summary>
		public void Show() {
			string text=GetText();
			if(text!="") {
				SetupListsL.Tell(text);
			}
		}

		public string GetText() {
			if(_listForms.Count==0) {
				return "";
			}
			List<string> listNames=_listForms.Select(x => x.name).Where(x => x!="").Distinct().ToList();
			List<string> listLines=new List<string> { Lans.g("FormOpenL","Could not be filled now, and left out:")+" "+_listForms.Count };
			listLines.AddRange(listNames.Take(COUNT_NAMED));
			if(listNames.Count>COUNT_NAMED) {
				listLines.Add("... "+Lans.g("FormOpenL","and others:")+" "+(listNames.Count-COUNT_NAMED));
			}
			return string.Join("\r\n",listLines)+(Reasons=="" ? "" : "\r\n"+Reasons);
		}
	}
}
