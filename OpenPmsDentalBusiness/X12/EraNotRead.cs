// What X835 cannot read of an ERA: an amount or a date that is none, one that is missing, and a segment that is not expected. It is said where the payment is shown, never taken for 0 or left out
// without a word, and automatic processing leaves the claim, or the whole ERA, to staff (docs/port-notes/READS-DEPOSITS.md, part 4). The OpenPMS API reads the same way and says it in the same words.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace OpenPmsDentalBusiness {
	public enum EnumEraNotReadKind {
		Amount,
		Date,
		///<summary>The payment has no amount or no check number.</summary>
		Missing,
		///<summary>A procedure code without its kind (AD, HC). It was read all the same.</summary>
		Code,
		///<summary>A segment that is not expected where it stands.</summary>
		Segment,
	}

	///<summary>What automatic processing leaves to staff because of it.</summary>
	public enum EnumEraNotReadLeaves {
		Claim,
		Era,
		Nothing,
	}

	///<summary>One value, or one segment, that could not be read.</summary>
	public sealed class EraNotRead {
		private const int LENGTH_TEXT=30;
		private const int LINES_SHOWN=4;
		public EnumEraNotReadKind Kind;
		///<summary>The segment and the element, such as SVC03. The segment alone when all of it is meant, and empty when that is no name of a segment.</summary>
		public string Place="";
		///<summary>X12Segment.SegmentIndex.</summary>
		public int SegmentIndex;
		///<summary>Hx835_Claim.ClpSegmentIndex, or null when it is about the payment itself.</summary>
		public int? ClpSegmentIndex;
		///<summary>The segment of the line of the claim that it is in, or null.</summary>
		public int? SvcSegmentIndex;
		///<summary>The procedure code of that line, or empty.</summary>
		public string ProcCode="";
		///<summary>As it stands in the ERA, shortened. For an amount and a date.</summary>
		public string Text="";
		///<summary>The sentence as the OpenPMS API gives it, when it read the ERA. Else empty.</summary>
		public string WordsOfApi="";

		public EnumEraNotReadLeaves Leaves {
			get {
				if(Kind==EnumEraNotReadKind.Code) {
					return EnumEraNotReadLeaves.Nothing;
				}
				return ClpSegmentIndex==null ? EnumEraNotReadLeaves.Era : EnumEraNotReadLeaves.Claim;
			}
		}

		///<summary>For staff. The API's answers have the same sentences.</summary>
		public string GetWords() {
			if(WordsOfApi!="") {
				return WordsOfApi;
			}
			if(Kind==EnumEraNotReadKind.Code) {
				return string.Format(Lans.g("X835","{0} stands without its code type; it was read as the procedure code."),ProcCode);
			}
			bool isAmount=Kind==EnumEraNotReadKind.Amount;
			string words;
			if(ClpSegmentIndex==null) {
				if(Kind==EnumEraNotReadKind.Missing) {
					words=Place=="TRN02" ? Lans.g("X835","This ERA has no check number.") : Lans.g("X835","This ERA doesn't say how much was paid.");
				}
				else if(Kind==EnumEraNotReadKind.Segment) {
					words=Place=="" ? Lans.g("X835","This ERA has a part that Open PMS doesn't know.") : string.Format(Lans.g("X835","This ERA has a part that Open PMS doesn't know ({0})."),Place);
				}
				else if(Place.StartsWith("PLB",StringComparison.Ordinal)) {
					words=string.Format(isAmount ? Lans.g("X835","The amount of a provider adjustment can't be read: \"{0}\".") : Lans.g("X835","The date of a provider adjustment can't be read: \"{0}\"."),Text);
				}
				else {
					words=string.Format(isAmount ? Lans.g("X835","The amount of this payment can't be read: \"{0}\".") : Lans.g("X835","The date of this payment can't be read: \"{0}\"."),Text);
				}
				return words+" "+Lans.g("X835","Check the ERA by hand; nothing of it is processed automatically.");
			}
			if(Kind==EnumEraNotReadKind.Segment) {
				words=Place=="" ? Lans.g("X835","This claim has a part that Open PMS doesn't know.") : string.Format(Lans.g("X835","This claim has a part that Open PMS doesn't know ({0})."),Place);
			}
			else if(ProcCode=="") {
				words=string.Format(isAmount ? Lans.g("X835","An amount of this claim can't be read: \"{0}\".") : Lans.g("X835","A date of this claim can't be read: \"{0}\"."),Text);
			}
			else {
				words=string.Format(isAmount ? Lans.g("X835","An amount for {1} can't be read: \"{0}\".") : Lans.g("X835","A date for {1} can't be read: \"{0}\"."),Text,ProcCode);
			}
			return words+" "+Lans.g("X835","Check the claim by hand.");
		}

		#region What is said
		///<summary>For the ERA window. Empty when there is nothing to say. What is about a claim has the patient's name before it.</summary>
		public static string GetTextEra(X835 x835) {
			List<string> listTexts=GetWordsEra(x835);
			listTexts.AddRange(x835.ListClaimsPaid.SelectMany(x => x.ListNotRead.Select(y => x.PatientName.ToString(false)+": "+y.GetWords())));
			return GetFirst(listTexts);
		}

		///<summary>For the windows of one claim, with the parts that are entered together. Empty when there is nothing to say.</summary>
		public static string GetTextClaims(List<Hx835_Claim> listHx835_Claims) {
			return GetFirst(listHx835_Claims.SelectMany(x => x.ListNotRead).Select(x => x.GetWords()).Distinct().ToList());
		}

		internal static string GetFirst(List<string> listTexts) {
			if(listTexts.Count<=LINES_SHOWN) {
				return string.Join("\r\n",listTexts);
			}
			return string.Join("\r\n",listTexts.Take(LINES_SHOWN-1))+"\r\n"+string.Format(Lans.g("X835","And {0} more."),listTexts.Count-LINES_SHOWN+1);
		}

		private static List<string> GetWordsEra(X835 x835) {
			List<string> listTexts=new List<string>();
			if(x835.CountSameNumber>0) {
				listTexts.Add(EraTransactions.GetTextCannotTell(x835.CountSameNumber));
			}
			listTexts.AddRange(x835.ListNotRead.Select(x => x.GetWords()));
			return listTexts;
		}

		///<summary>Why automatic processing leaves the claim to staff. Empty when nothing of this keeps it from being processed.</summary>
		public static string GetReasonNotProcessed(Hx835_Claim hx835_Claim) {
			List<string> listTexts=hx835_Claim.Era==null ? new List<string>() : GetWordsEra(hx835_Claim.Era);
			listTexts.AddRange(new[] { hx835_Claim }.Concat(hx835_Claim.GetOtherNotDetachedSplitClaims()).SelectMany(x => x.ListNotRead).Where(x => x.Leaves!=EnumEraNotReadLeaves.Nothing)
				.Select(x => x.GetWords()).Distinct());
			return string.Join("\r\n",listTexts);
		}

		///<summary>The same for the whole ERA, because it is about the payment itself.</summary>
		public static string GetReasonNotProcessed(X835 x835) {
			return string.Join("\r\n",GetWordsEra(x835));
		}
		#endregion What is said

		#region Reading a value
		///<summary>Digits with one sign and one decimal point, and blanks around them. Empty is 0. A comma can be either a decimal or a thousands separator: not readable.</summary>
		public static bool TryReadAmount(string element,out decimal amount) {
			string text=element.Trim();
			amount=0;
			return text=="" || decimal.TryParse(text,NumberStyles.AllowLeadingSign|NumberStyles.AllowTrailingSign|NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out amount);
		}

		///<summary>CCYYMMDD. Empty, zeros and the year 1 are how payers write that there is no date: DateTime.MinValue.</summary>
		public static bool TryReadDate(string element,out DateTime date) {
			string text=element.Trim();
			date=DateTime.MinValue;
			if(text.Trim('0')=="") {
				return true;
			}
			if(text.Length<8 || !DateTime.TryParseExact(text.Substring(0,8),"yyyyMMdd",CultureInfo.InvariantCulture,DateTimeStyles.None,out DateTime dateRead)) {
				return false;
			}
			if(dateRead.Year==1) {
				return true;
			}
			if(dateRead.Year<1880 || dateRead.Year>=DateTime.MaxValue.Year) {
				return false;
			}
			date=dateRead;
			return true;
		}

		///<summary>0 when it cannot be read, and then it is in the list.</summary>
		public static decimal ReadAmount(X12Segment segment,int element,List<EraNotRead> listEraNotReads) {
			if(!TryReadAmount(segment.Get(element),out decimal amount)) {
				listEraNotReads.Add(Of(EnumEraNotReadKind.Amount,segment,element));
			}
			return amount;
		}

		///<summary>One that is shown only: with two decimals, or as it stands in the ERA when it cannot be read.</summary>
		public static void ReadAmount(Hx835_Info hx835_Info,X12Segment segment,int element,List<EraNotRead> listEraNotReads) {
			int count=listEraNotReads.Count;
			decimal amount=ReadAmount(segment,element,listEraNotReads);
			hx835_Info.IsNotRead=listEraNotReads.Count>count;
			hx835_Info.FieldValue=hx835_Info.IsNotRead ? segment.Get(element) : amount.ToString("f2");
		}

		///<summary>DateTime.MinValue when there is none or it cannot be read; in the second case it is in the list.</summary>
		public static DateTime ReadDate(X12Segment segment,int element,List<EraNotRead> listEraNotReads) {
			if(!TryReadDate(segment.Get(element),out DateTime date)) {
				listEraNotReads.Add(Of(EnumEraNotReadKind.Date,segment,element));
			}
			return date;
		}

		public static EraNotRead Of(EnumEraNotReadKind kind,X12Segment segment,int element) {
			EraNotRead eraNotRead=new EraNotRead { Kind=kind,Place=segment.SegmentID+element.ToString("00",CultureInfo.InvariantCulture),SegmentIndex=segment.SegmentIndex };
			if(kind==EnumEraNotReadKind.Amount || kind==EnumEraNotReadKind.Date) {
				string text=segment.Get(element);
				eraNotRead.Text=text.Length>LENGTH_TEXT ? text.Substring(0,LENGTH_TEXT) : text;
			}
			return eraNotRead;
		}

		public static EraNotRead OfSegment(X12Segment segment) {
			bool isName=segment.SegmentID.Length<=3 && !segment.SegmentID.Any(x => char.IsLower(x));//Anything else can be text of the ERA, and is not repeated.
			return new EraNotRead { Kind=EnumEraNotReadKind.Segment,Place=isName ? segment.SegmentID : "",SegmentIndex=segment.SegmentIndex };
		}
		#endregion Reading a value
	}
}
