// SCRIBE-7 (docs/specs/scribe-orders-documents-visits.md, section 2, the claim narrative; docs/port-notes/SCRIBE-7.md): how much of a claim's note the
// payer gets, for each electronic format the program writes and for each printed claim form. The program keeps 400 characters. A 5010 dental claim
// takes 400 (5 notes of 80), a 5010 medical one 80 and an institutional one more than the program keeps (X837_5010), RAMQ
// 200 (Ramq); Renaissance takes any text. A printed form shows what its Remarks box holds. Where the attachment's ID is sent in front of the note
// (NEA's number), it takes its part. ToNote makes a text of one paragraph with the characters claims carry.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Text;
using System.Linq;
using System.Text;
using OpenPmsDentalBusiness.Eclaims;

namespace OpenPmsDentalBusiness.Api.Speech {
	public sealed class ClaimNoteRoom {
		///<summary>claim.ClaimNote, and Edit Claim's box.</summary>
		public const int MaxKept=400;
		///<summary>The most characters the note may have.</summary>
		public int Max { get; }
		///<summary>The claim is printed: its form, which may show less than Max.</summary>
		public ClaimForm? Form { get; }
		///<summary>What is sent or printed in front of the note, "" for nothing.</summary>
		private readonly string _textBefore;

		private ClaimNoteRoom(int max,ClaimForm? claimForm,string textBefore) {
			Max=max;
			Form=claimForm;
			_textBefore=textBefore;
		}

		///<summary>clearinghouse: the one the claim goes to, null for none. claimForm: the claim's form when it is printed, null when it is sent
		///electronically.</summary>
		public static ClaimNoteRoom For(OpenPmsDentalBusiness.Claim claim,OpenPmsDentalBusiness.Clearinghouse? clearinghouse,EnumClaimMedType claimMedType,
			ClaimForm? claimForm)
		{
			bool isPrinted=claimForm!=null || clearinghouse==null;
			bool isIdLeftOut=!isPrinted && clearinghouse!.Eformat!=ElectronicClaimFormat.x837D_4010 && (X837_5010.IsDentiCal(clearinghouse)
				|| X837_5010.IsClaimConnect(clearinghouse) || OpenPmsApiClaimAttachments.IsApiConnection(clearinghouse));
			string textBefore=string.IsNullOrEmpty(claim.AttachmentID) || isIdLeftOut ? "" : claim.AttachmentID+" ";
			int max=isPrinted ? MaxKept : GetMax(clearinghouse!.Eformat,claimMedType);
			return new ClaimNoteRoom(Math.Min(MaxKept,Math.Max(0,max-(isPrinted ? 0 : textBefore.Length))),claimForm,textBefore);
		}

		///<summary>What the format carries of a claim's note.</summary>
		public static int GetMax(ElectronicClaimFormat electronicClaimFormat,EnumClaimMedType claimMedType) {
			switch(electronicClaimFormat) {
				case ElectronicClaimFormat.x837D_4010://no longer sent (ClaimFormat4010); what fitted stays written so
					return 80;
				case ElectronicClaimFormat.x837D_5010_dental:
				case ElectronicClaimFormat.x837_5010_med_inst:
					return claimMedType==EnumClaimMedType.Medical ? 80 : MaxKept;
				case ElectronicClaimFormat.Ramq:
					return 200;
				default://Renaissance has no bound; the Canadian and Dutch formats carry no note, and it is only printed
					return MaxKept;
			}
		}

		///<summary>How many characters of the note the printed form shows, all of them for a claim sent electronically or a form without the box.</summary>
		public int CountPrinted(string note) {
			ClaimFormItem? claimFormItem=Form?.Items?.FirstOrDefault(x => x.FieldName=="Remarks");
			string text=_textBefore+note;
			if(claimFormItem==null || claimFormItem.Width<=0 || claimFormItem.Height<=0 || text=="") {
				return note.Length;
			}
			//Printed in hundredths of an inch: a picture of 100 dots to the inch measures the same.
			using Bitmap bitmap=new Bitmap(1,1);
			bitmap.SetResolution(100,100);
			using Graphics g=Graphics.FromImage(bitmap);
			g.TextRenderingHint=TextRenderingHint.AntiAlias;
			using Font font=new Font(string.IsNullOrEmpty(Form!.FontName) ? "Arial" : Form.FontName,Form.FontSize<=0 ? 9 : Form.FontSize);
			using StringFormat stringFormat=new StringFormat(StringFormat.GenericDefault);
			stringFormat.FormatFlags|=StringFormatFlags.LineLimit;//a line cut in half cannot be read
			g.MeasureString(text,font,new SizeF(claimFormItem.Width,claimFormItem.Height),stringFormat,out int charactersFitted,out _);
			return Math.Max(0,Math.Min(note.Length,charactersFitted-_textBefore.Length));
		}

		private static readonly Dictionary<char,string> _dictPlain=new Dictionary<char,string> { { '\u2018',"'" },{ '\u2019',"'" },{ '\u201C',"\"" },
			{ '\u201D',"\"" },{ '\u2013',"-" },{ '\u2014',"-" },{ '\u2011',"-" },{ '\u2026',"..." },{ '\u00A0'," " },{ '\u2022',"-" } };

		///<summary>The text as a claim's note: one paragraph, plain quotes and dashes (electronic claims drop others).</summary>
		public static string ToNote(string text) {
			StringBuilder stringBuilder=new StringBuilder();
			foreach(char c in text) {
				stringBuilder.Append(_dictPlain.TryGetValue(c,out string? plain) ? plain : c.ToString());
			}
			return string.Join(" ",stringBuilder.ToString().Split((char[]?)null,StringSplitOptions.RemoveEmptyEntries));
		}
	}
}
