// LEGACY-SEND, slice LS-7 (docs/specs/canada-claims-program.md, C3): an answer of Canada's claim networks read into the fields that the OpenPMS API records and posts (CanadianAnswer). The API posts what
// Canadian.EOBImportHelper posted from the same message; it decides what, this only reads. Nothing is logged of it: an answer is about a patient.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using CodeBase;
using OpenPmsDentalBusiness.Api;

namespace OpenPmsDentalBusiness.Eclaims {
	public static class CanadianAnswerReader {
		///<summary>Whether the mailbox's answer is the one of version 02 that it is empty, which is no message and has no fields.</summary>
		public static bool IsMailboxEmpty(string text) {
			return text.Length>=25 && text.Substring(12).StartsWith("NO MORE ITEMS",StringComparison.Ordinal);
		}

		///<summary>text: CdaAnswer.Text, whole. Throws ApplicationException for one that cannot be read, in words without anything of it: then it is not known what the carrier said, and a person reads the text.
		///</summary>
		public static CanadianAnswer Read(string text) {
			try {
				CCDFieldInputter ccdFieldInputter=new CCDFieldInputter(text);
				CanadianAnswer canadianAnswer=new CanadianAnswer { Message=ReadMessage(ccdFieldInputter) };
				string embedded=GetValue(ccdFieldInputter,"G40")??"";
				if(ReadNumber(GetValue(ccdFieldInputter,"G39"))>0) {
					if(embedded.Trim()=="") {
						throw new FormatException("the embedded message is missing");
					}
					canadianAnswer.Embedded=new CanadianEmbedded { Text=embedded,Message=ReadMessage(new CCDFieldInputter(embedded)) };
				}
				return canadianAnswer;
			}
			catch(Exception ex) when(ex is ApplicationException || ex is ArgumentException || ex is FormatException || ex is OverflowException || ex is NullReferenceException) {//how CCDFieldInputter ends for a text that is no whole message
				throw new ApplicationException(Lans.g("Canadian","The carrier's answer could not be read."));//without ex: its words can quote the message
			}
		}

		///<summary>The same answer without the one inside it, which is another carrier's. text as Read takes it; one without another inside, or that cannot be read, stays as it is.</summary>
		public static string WithoutEmbedded(string text) {
			try {
				return new CCDFieldInputter(text).GetFieldById("G40")==null ? text : CutEmbedded(text);
			}
			catch(Exception ex) when(ex is ApplicationException || ex is ArgumentException || ex is FormatException || ex is OverflowException || ex is NullReferenceException) {
				return text;
			}
		}

		private static string CutEmbedded(string text) {
			return string.Concat(new CCDFieldInputter(text).GetLoadedFields().Where(x => x.fieldId!="G40").Select(x => x.fieldId=="G39" ? "0000" : x.valuestr));
		}

		private static CanadianMessage ReadMessage(CCDFieldInputter ccdFieldInputter) {
			CanadianMessage canadianMessage=new CanadianMessage {
				FormatVersion=GetValue(ccdFieldInputter,"A03")??"",
				MessageType=ccdFieldInputter.MsgType,
				OfficeSequenceNumber=ReadNumber(ccdFieldInputter.GetFieldsById("A02")[0].valuestr),//a reconciliation names the claims' numbers after its own
				TotalAmountOfService=ReadMoneyOrNone(GetValue(ccdFieldInputter,"G04")),
				ErrorCodes=ccdFieldInputter.GetFieldsById("G08").Select(x => x.valuestr.Trim()).Where(x => x!="").ToList(),
			};
			if(!canadianMessage.MessageType.In("15","16")) {//there these fields are those of the payments listed
				canadianMessage.CarrierID=GetValue(ccdFieldInputter,"A05");
				canadianMessage.TransRefNum=GetValue(ccdFieldInputter,"G01");//with its spaces: a reversal has to name it so
			}
			else {
				canadianMessage.TransRefNum=ccdFieldInputter.GetFieldsById("G01").FirstOrDefault()?.valuestr;
			}
			string ackCode=(GetValue(ccdFieldInputter,"G05")??"").Trim();
			canadianMessage.AckCode=ackCode=="" ? null : ackCode;
			if(canadianMessage.MessageType.In("21","23")) {
				canadianMessage.Eob=ReadEob(ccdFieldInputter);
			}
			return canadianMessage;
		}

		private static CanadianEob ReadEob(CCDFieldInputter ccdFieldInputter) {
			CanadianEob canadianEob=new CanadianEob { HasValidPaymentLines=ccdFieldInputter.HasValidPaymentLines() };
			foreach(Dictionary<string,string> dictionaryFields in Split(ccdFieldInputter,"F07","G13","G14","G15","G56","G57","G58","G59","G60","G61","G16","G17")) {
				canadianEob.Lines.Add(new CanadianEobLine {
					LineNumber=ReadNumber(dictionaryFields["F07"]),
					Deductible=ReadMoneyOrNone(dictionaryFields.GetValueOrDefault("G13")),
					Percentage=dictionaryFields.TryGetValue("G14",out string? percentage) ? ReadNumber(percentage) : (int?)null,
					Benefit=ReadMoneyOrNone(dictionaryFields.GetValueOrDefault("G15")),
					Lab1=ReadLab(dictionaryFields,"G56","G57","G58"),
					Lab2=ReadLab(dictionaryFields,"G59","G60","G61"),
					NoteNumbers=ReadNumbers(dictionaryFields,"G16","G17"),
				});
			}
			foreach(Dictionary<string,string> dictionaryFields in Split(ccdFieldInputter,"G18","G19","G44","G21","G22","G23","G24","G25")) {
				canadianEob.CarrierProcs.Add(new CanadianEobCarrierProc {
					LineNumbers=dictionaryFields["G18"].Where(x => x>='1' && x<='7').Select(x => x-'0').ToList(),//"0000002", from some carriers "      2"
					ProcCode=(dictionaryFields.GetValueOrDefault("G19")??"").Trim(),
					LabEligibleAmount=ReadMoneyOrNone(dictionaryFields.GetValueOrDefault("G44")),
					Deductible=ReadMoneyOrNone(dictionaryFields.GetValueOrDefault("G21"))??0,
					Percentage=ReadNumber(dictionaryFields.GetValueOrDefault("G22")),
					Benefit=ReadMoneyOrNone(dictionaryFields.GetValueOrDefault("G23"))??0,
					NoteNumbers=ReadNumbers(dictionaryFields,"G24","G25"),
				});
			}
			bool isNumbered=ccdFieldInputter.GetFieldsById("G45").Length>0;//not in version 02: there the place is the number
			int number=0;
			foreach(CCDField ccdField in ccdFieldInputter.GetFieldsByIds("G45","G26")) {
				if(ccdField.fieldId=="G45") {
					number=ReadNumber(ccdField.valuestr);
					continue;
				}
				number=isNumbered ? number : number+1;
				canadianEob.Notes.Add(new CanadianEobNotesItem { Number=number,Text=ccdField.valuestr });
			}
			return canadianEob;
		}

		///<summary>The fields of each group that begins with the first one of arrayFieldIds.</summary>
		private static List<Dictionary<string,string>> Split(CCDFieldInputter ccdFieldInputter,params string[] arrayFieldIds) {
			List<Dictionary<string,string>> listGroups=new List<Dictionary<string,string>>();
			foreach(CCDField ccdField in ccdFieldInputter.GetFieldsByIds(arrayFieldIds)) {
				if(ccdField.fieldId==arrayFieldIds[0]) {
					listGroups.Add(new Dictionary<string,string>(StringComparer.Ordinal));
				}
				listGroups[^1][ccdField.fieldId]=ccdField.valuestr;
			}
			return listGroups;
		}

		private static CanadianEobLab? ReadLab(Dictionary<string,string> dictionaryFields,string idDeductible,string idPercentage,string idBenefit) {
			if(!dictionaryFields.ContainsKey(idBenefit)) {//not in version 02
				return null;
			}
			return new CanadianEobLab { Deductible=ReadMoneyOrNone(dictionaryFields.GetValueOrDefault(idDeductible))??0,Percentage=ReadNumber(dictionaryFields.GetValueOrDefault(idPercentage)),
				Benefit=ReadMoneyOrNone(dictionaryFields[idBenefit])??0 };
		}

		private static List<int> ReadNumbers(Dictionary<string,string> dictionaryFields,params string[] arrayFieldIds) {
			return arrayFieldIds.Where(x => dictionaryFields.ContainsKey(x)).Select(x => ReadNumber(dictionaryFields[x])).ToList();
		}

		///<summary>Null where the message has no such field. Of several the first.</summary>
		private static string? GetValue(CCDFieldInputter ccdFieldInputter,string fieldId) {
			return ccdFieldInputter.GetFieldsById(fieldId).FirstOrDefault()?.valuestr;
		}

		///<summary>Some carriers send blanks for 0. Throws FormatException for what is no number.</summary>
		private static int ReadNumber(string? value) {
			return string.IsNullOrWhiteSpace(value) ? 0 : int.Parse(value.Trim(),NumberStyles.None,CultureInfo.InvariantCulture);
		}

		///<summary>Cents, with a sign perhaps, as dollars.</summary>
		private static decimal? ReadMoneyOrNone(string? value) {
			if(value==null) {
				return null;
			}
			return string.IsNullOrWhiteSpace(value) ? 0 : decimal.Parse(value.Trim(),NumberStyles.AllowLeadingSign,CultureInfo.InvariantCulture)/100;
		}
	}
}
