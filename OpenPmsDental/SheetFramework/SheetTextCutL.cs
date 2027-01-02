// Before a sheet is printed or made into a PDF: staff are told which text does not fit into its field (SheetTextFit), once for all sheets of a print. A prescription that lacks a part of what is
// prescribed is refused; anything else may be printed all the same.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using CodeBase;
using OpenPmsDentalBusiness;

namespace OpenPmsDental {
	public static class SheetTextCutL {
		///<summary>Tests only: answers the question without a window.</summary>
		public static Func<string,bool>? FuncAskOverride { get; set; }

		///<summary>For one sheet that is not laid out yet; it stays as it is. isPaper, isPdf: what is made of it. False when nothing is to be made: it was refused, or the user said No.</summary>
		public static bool MayGoOn(Sheet sheet,bool isPaper,bool isPdf,DataSet? dataSet=null,Statement? statement=null,MedLab? medLab=null) {
			ForgetUnknown(sheet);
			List<(Sheet sheetLaidOut,bool isPdf,Sheet sheet)> listLaidOut=new List<(Sheet sheetLaidOut,bool isPdf,Sheet sheet)>();
			foreach(bool isPdfNow in new[] { false,true }.Where(x => x ? isPdf : isPaper)) {
				Sheet sheetLaidOut=SheetTextFit.LayOutCopy(sheet,isPdfNow,dataSet,statement,medLab);
				if(!IsOnOnePaper(sheetLaidOut,isPdfNow)) {
					return false;
				}
				listLaidOut.Add((sheetLaidOut,isPdfNow,sheet));
			}
			return Ask(FindMissing(listLaidOut),isPdf:!isPaper);
		}

		///<summary>For several sheets that are printed one after the other: one question for all of them.</summary>
		public static bool MayPrint(List<Sheet> listSheets) {
			listSheets.ForEach(x => ForgetUnknown(x));
			return Ask(FindMissing(listSheets.ConvertAll(x => (SheetTextFit.LayOutCopy(x,isPdf:false),false,x))),isPdf:false);
		}

		///<summary>A new try of the user asks the API again, which may be back.</summary>
		private static void ForgetUnknown(Sheet sheet) {
			if(sheet.People?.IsUnknown==true) {
				sheet.People=null;
			}
		}

		///<summary>Whose the names are is asked at most once for all of them, before anything else. The sheets that are printed afterwards know it too.</summary>
		private static List<SheetCutField> FindMissing(List<(Sheet sheetLaidOut,bool isPdf,Sheet sheet)> listLaidOut) {
			List<Sheet> listSheets=listLaidOut.Where(x => SheetTextFit.NeedsPeople(x.sheetLaidOut,x.isPdf)).Select(x => x.sheet).Distinct().ToList();
			FormOpenL.ReadPeople(listSheets);
			List<SheetCutField> listCut=new List<SheetCutField>();
			foreach((Sheet sheetLaidOut,bool isPdf,Sheet sheet) in listLaidOut) {
				sheetLaidOut.People=sheet.People;
				listCut.AddRange(SheetTextFit.FindMissing(sheetLaidOut,isPdf).Select(x => new SheetCutField(sheet,x.Field,x.Shorter,x.IsRefused)));
			}
			return listCut;
		}

		///<summary>For the sheets of one print or PDF, which are laid out. True: names without room are shortened in them.</summary>
		///<param name="isKnown">The user has been asked about them. What is prescribed is refused all the same.</param>
		///<param name="isSilent">Nobody is there to be asked: a line goes into the log, and the print goes on, but not without a part of what is prescribed.</param>
		public static bool MayGoOnLaidOut(IEnumerable<Sheet> listSheets,bool isPdf,bool isKnown=false,bool isSilent=false) {
			List<Sheet> listLaidOut=listSheets.ToList();
			foreach(Sheet sheet in listLaidOut) {
				if(!IsOnOnePaper(sheet,isPdf,isSilent)) {
					return false;
				}
				SheetTextFit.MakeFit(sheet,isPdf);
				if(!isKnown) {
					ForgetUnknown(sheet);
				}
			}
			List<SheetCutField> listCut;
			if(isSilent) {//nobody is there who waits
				listCut=listLaidOut.SelectMany(x => SheetTextFit.FindMissing(x,isPdf)).ToList();
				foreach(IGrouping<Sheet,SheetCutField> grouping in listCut.GroupBy(x => x.Sheet)) {
					SheetTextFit.WriteLog(grouping.Key,grouping.Select(x => x.Field).ToList(),isPdf);
				}
			}
			else {
				listCut=FindMissing(listLaidOut.ConvertAll(x => (x,isPdf,x)));
			}
			bool mayGoOn=(isKnown || isSilent) && !listCut.Exists(x => x.IsRefused) ? true : !isSilent && Ask(listCut,isPdf);
			if(mayGoOn) {
				listCut.Select(x => x.Sheet).Distinct().ToList().ForEach(x => SheetTextFit.ShortenNames(x,isPdf));
			}
			return mayGoOn;
		}

		///<summary>False when a prescription would not stand on one paper with its signature: the user is told, or the log.</summary>
		private static bool IsOnOnePaper(Sheet sheetLaidOut,bool isPdf,bool isSilent=false) {
			if(SheetPrescriptionRoom.IsOnOnePaper(sheetLaidOut)) {
				return true;
			}
			string text=SheetPrescriptionRoom.GetTextRefused(sheetLaidOut.SheetType,isPdf);
			if(isSilent) {
				Logger.WriteLine(text.Replace("\r\n"," ")+" SheetDefNum "+sheetLaidOut.SheetDefNum,"Sheets");
			}
			else {
				SetupListsL.Tell(text);
			}
			return false;
		}

		private static bool Ask(List<SheetCutField> listCut,bool isPdf) {
			if(listCut.Count==0) {
				return true;
			}
			List<SheetCutField> listRefused=listCut.FindAll(x => x.IsRefused);
			if(listRefused.Count>0) {
				SetupListsL.Tell(SheetTextFit.GetTextRefused(listRefused,isPdf));
				return false;
			}
			string question=SheetTextFit.GetTextQuestion(listCut,isPdf);
			return FuncAskOverride?.Invoke(question)??MsgBox.Show(MsgBoxButtons.YesNo,question);
		}
	}
}
