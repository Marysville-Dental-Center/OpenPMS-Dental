// What is in a signature (docs/specs/api-trial.md, 4.3). It is encrypted with the texts of its row, which can hold the time and keys, and one made with the E button holds the time as well: two
// signatures of the same person are then different texts. So each is opened as the program does it, with the key it makes of the row as it is stored, and what is in it is compared.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;

namespace ApiTrialTests {
	public static class Signatures {
		private const string PROCEDURE_NOTE="procnote";
		private const string TREATMENT_PLAN="treatplan";
		private const string DOCUMENT="document";
		private const string SHEET_FIELD="sheetfield";
		private const string EFORM_FIELD="eformfield";
		///<summary>The program's box writes these two lines (SignatureBoxWrapper.butESign_Click).</summary>
		private const string DATE_SIGNED="\r\nDate Signed: ";
		public static readonly string[] Tables=new[] { PROCEDURE_NOTE,TREATMENT_PLAN,DOCUMENT,SHEET_FIELD,EFORM_FIELD };

		///<summary>The points of the drawing, or the text of an electronic signature. Null when the signature does not belong to the row as it is stored: the program calls it invalid. A pad's
		///needs the pad's software. folderFiles: the side's image folder, for a picture, whose signature is bound to its file.</summary>
		public static string? Open(TableShape tableShape,Row row,string column,Func<string,TableRows?> funcGetRows,string folderFiles="") {
			string signature=Get(tableShape,row,column);
			if(tableShape.Name==SHEET_FIELD || tableShape.Name==EFORM_FIELD) {//the first character says whether a Topaz pad made it (FormSheetFillEdit, SignatureBoxSaves)
				if(signature.StartsWith("1",StringComparison.Ordinal)) {
					return null;
				}
				signature=signature.Length>0 ? signature.Substring(1) : "";
			}
			CultureInfo cultureInfo=CultureInfo.CurrentCulture;
			TrialCulture.Set();//a side's own: dates and amounts are in the key
			try {
				foreach(string keyText in GetKeyTexts(tableShape,row,column,funcGetRows,folderFiles)) {
					string text=keyText.Replace("\r\n","\n");
					foreach(string keyTextTried in new[] { text,keyText,text.Replace("\n","\r\n") }.Distinct()) {//as SignatureBoxWrapper.FillSignature
						using SignatureBox signatureBox=new SignatureBox();
						if(tableShape.Name==TREATMENT_PLAN) {
							signatureBox.SetKeyString(TreatPlans.GetHashStringForSignature(keyTextTried));
						}
						else if(tableShape.Name==DOCUMENT) {
							signatureBox.SetKeyString(keyTextTried);
						}
						else {
							signatureBox.SetAutoKeyData(keyTextTried);
						}
						signatureBox.SetSigString(signature);
						if(signatureBox.IsDigitalSignature() || signatureBox.NumberOfTabletPoints()>0) {
							return signatureBox.GetPointStringForWebTest();
						}
					}
				}
				return null;
			}
			finally {
				CultureInfo.CurrentCulture=cultureInfo;
			}
		}

		///<summary>Who signed, and when with the E button; no time for a drawing.</summary>
		public static (string Who,string Time) Split(string content) {
			int index=content.LastIndexOf(DATE_SIGNED,StringComparison.Ordinal);
			return index<0 ? (content,"") : (content.Substring(0,index),content.Substring(index+DATE_SIGNED.Length));
		}

		private static string Get(TableShape tableShape,Row row,string column) {
			return row.Values[tableShape.GetPosition(column)]??"";
		}

		private static DateTime GetDate(string value) {
			return DateTime.TryParse(value,CultureInfo.InvariantCulture,DateTimeStyles.None,out DateTime dateTime) ? dateTime : DateTime.MinValue;
		}

		///<summary>The rows of the form that this one is of.</summary>
		private static IEnumerable<Row> GetFields(TableShape tableShape,Row row,string columnForm,string columnOrder,Func<string,TableRows?> funcGetRows) {
			TableRows? tableRows=funcGetRows(tableShape.Name);
			return tableRows==null ? Enumerable.Empty<Row>() : tableRows.Rows.Values.Where(x => Get(tableShape,x,columnForm)==Get(tableShape,row,columnForm))
				.OrderBy(x => long.Parse(Get(tableShape,x,columnOrder),CultureInfo.InvariantCulture)).ThenBy(x => long.Parse(x.Key,CultureInfo.InvariantCulture));
		}

		private static IEnumerable<string> GetKeyTexts(TableShape tableShape,Row row,string column,Func<string,TableRows?> funcGetRows,string folderFiles) {
			if(tableShape.Name==DOCUMENT) {//as ImageStore.GetHashString, which reads the settings of a database; at last without the file, as older versions signed
				byte[] arrayNote=Encoding.UTF8.GetBytes(Get(tableShape,row,"Note"));
				byte[] arrayFile=FileComparer.ReadDocument(tableShape,row,funcGetRows,folderFiles);
				yield return Encoding.ASCII.GetString(MD5.HashData(arrayFile.Concat(arrayNote).ToArray()));
				yield return ChartLetters.GetSignatureKeyData(arrayFile);//a chart letter's is bound to its file alone
				yield return Encoding.ASCII.GetString(MD5.HashData(new byte[1].Concat(arrayNote).ToArray()));
				yield break;
			}
			if(tableShape.Name==SHEET_FIELD) {//as Sheets.GetSignatureKey: every field of the sheet in the order of the keys, its parameters too
				yield return OpenPmsDentalBusiness.UI.SigBox.GetSignatureKeySheets(GetFields(tableShape,row,"SheetNum","SheetFieldNum",funcGetRows)
					.Select(x => new SheetField { FieldType=(SheetFieldType)int.Parse(Get(tableShape,x,"FieldType"),CultureInfo.InvariantCulture),FieldValue=Get(tableShape,x,"FieldValue") }).ToList());
				yield break;
			}
			if(tableShape.Name==EFORM_FIELD) {//as EFormFields.GetForForm orders them
				yield return EForms.GetSignatureKeyData(GetFields(tableShape,row,"EFormNum","ItemOrder",funcGetRows)
					.Select(x => new EFormField { FieldType=(EnumEFormFieldType)int.Parse(Get(tableShape,x,"FieldType"),CultureInfo.InvariantCulture),ValueString=Get(tableShape,x,"ValueString") }).ToList());
				yield break;
			}
			if(tableShape.Name==TREATMENT_PLAN) {
				TreatPlan treatPlan=new TreatPlan { Note=Get(tableShape,row,"Note"),DateTP=GetDate(Get(tableShape,row,"DateTP")),SignatureText=Get(tableShape,row,"SignatureText"),
					SignaturePracticeText=Get(tableShape,row,"SignaturePracticeText") };
				TableRows? tableRowsProcTP=funcGetRows("proctp");
				List<ProcTP> listProcTPs=tableRowsProcTP==null ? new List<ProcTP>() : tableRowsProcTP.Rows.Values.Where(x => Get(tableRowsProcTP.Shape,x,"TreatPlanNum")==row.Key)
					.OrderBy(x => long.Parse(Get(tableRowsProcTP.Shape,x,"ItemOrder"),CultureInfo.InvariantCulture))
					.Select(x => new ProcTP { Descript=Get(tableRowsProcTP.Shape,x,"Descript"),PatAmt=double.Parse(Get(tableRowsProcTP.Shape,x,"PatAmt"),CultureInfo.InvariantCulture) }).ToList();
				yield return TreatPlans.GetKeyDataForSignatureHash(treatPlan,listProcTPs);
				yield return TreatPlans.GetKeyDataForSignatureHash(treatPlan,listProcTPs,CultureInfo.InvariantCulture);//as the API signs
				yield break;
			}
			//Not with new: that reads the settings of a database, and the comparison has none.
			Procedure procedure=(Procedure)RuntimeHelpers.GetUninitializedObject(typeof(Procedure));
			procedure.Note=Get(tableShape,row,"Note");
			procedure.UserNum=long.Parse(Get(tableShape,row,column=="Signature2" ? "UserNum2" : "UserNum"),CultureInfo.InvariantCulture);
			yield return Procedures.GetSignatureKeyData(procedure);
			TableRows? tableRowsProcedure=funcGetRows("procedurelog");
			TableRows? tableRowsItem=funcGetRows("procgroupitem");
			string procNum=Get(tableShape,row,"ProcNum");
			if(tableRowsProcedure==null || tableRowsItem==null || !tableRowsProcedure.Rows.TryGetValue(procNum,out Row? rowProcedure)) {
				yield break;
			}
			procedure.ProcDate=GetDate(Get(tableRowsProcedure.Shape,rowProcedure,"ProcDate"));
			procedure.DateEntryC=GetDate(Get(tableRowsProcedure.Shape,rowProcedure,"DateEntryC"));
			yield return GroupNotes.GetSignatureKey(procedure,tableRowsItem.Rows.Values.Where(x => Get(tableRowsItem.Shape,x,"GroupNum")==procNum)
				.OrderBy(x => long.Parse(Get(tableRowsItem.Shape,x,"ProcNum"),CultureInfo.InvariantCulture))
				.Select(x => new ProcGroupItem { ProcGroupItemNum=long.Parse(x.Key,CultureInfo.InvariantCulture) }).ToList());
		}
	}
}
