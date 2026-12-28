// What a sent message says, whoever built it: the program and the OpenPMS API write the same message with other line lengths, encodings and orders of the headers, and nobody who reads it sees
// that. What a reader sees, and who got it, must be the same (docs/specs/api-trial.md, 4.13).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using MimeKit;

namespace ApiTrialTests {
	public static class MailText {
		public const string HEADER="Header.";
		public const string DELIVERY="Delivery.";
		private const string PART="Part ";
		///<summary>Of the one message only: its time, its own number, and how its text was packed for the way.</summary>
		private static readonly HashSet<string> _hashSetOfTheMessage=new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "Date","Message-ID","MIME-Version","Content-Type","Content-Transfer-Encoding",
			"Content-Disposition","Content-ID","Content-Description" };

		///<summary>arrayMessage: null for one that was refused before its text came. delivery: the stand-in's own file; whatever it says is compared but times and the message's own numbers.</summary>
		public static SortedDictionary<string,string> Read(byte[]? arrayMessage,string delivery) {
			SortedDictionary<string,string> dictTexts=new SortedDictionary<string,string>(StringComparer.Ordinal);
			using(JsonDocument jsonDocument=JsonDocument.Parse(delivery)) {
				AddDelivery(dictTexts,DELIVERY.TrimEnd('.'),jsonDocument.RootElement);
			}
			if(arrayMessage==null) {
				return dictTexts;
			}
			using MemoryStream memoryStream=new MemoryStream(arrayMessage);
			using MimeMessage mimeMessage=MimeMessage.Load(memoryStream);
			foreach(IGrouping<string,Header> grouping in mimeMessage.Headers.Where(x => !_hashSetOfTheMessage.Contains(x.Field)).GroupBy(x => x.Field,StringComparer.OrdinalIgnoreCase)) {
				dictTexts[HEADER+grouping.Key]=string.Join(" | ",grouping.Select(x => InternetAddressList.TryParse(x.Value,out InternetAddressList list) && list.Mailboxes.Any(y => y.Address.Contains('@'))
					? string.Join(", ",list.Mailboxes.Select(y => (string.IsNullOrEmpty(y.Name) ? "" : y.Name+" ")+"<"+y.Address+">")) : Regex.Replace(x.Value,@"\s+"," ").Trim()));
			}
			int count=0;
			AddPart(dictTexts,mimeMessage.Body,"",ref count);
			return dictTexts;
		}

		private static void AddDelivery(SortedDictionary<string,string> dictTexts,string name,JsonElement jsonElement) {
			if(jsonElement.ValueKind==JsonValueKind.Object) {
				foreach(JsonProperty jsonProperty in jsonElement.EnumerateObject()) {
					AddDelivery(dictTexts,name+"."+jsonProperty.Name,jsonProperty.Value);
				}
				return;
			}
			string value=jsonElement.ValueKind==JsonValueKind.Array ? string.Join(", ",jsonElement.EnumerateArray().Select(x => x.ToString())) : jsonElement.ToString();
			if(!Regex.IsMatch(value,@"^\d{4}-\d\d-\d\d[T ]|^\d+\.eml$",RegexOptions.CultureInvariant)) {
				dictTexts[name]=value;
			}
		}

		///<summary>By number in their order: the kind of the part, how it is shown, its name and what is in it. A part that holds others says only its kind; whether there is one around a single part
		///is no matter of the reader's.</summary>
		private static void AddPart(SortedDictionary<string,string> dictTexts,MimeEntity? mimeEntity,string inside,ref int count) {
			if(mimeEntity is Multipart multipart) {
				string kind=multipart.Count<2 ? inside : (inside=="" ? "" : inside+" in ")+multipart.ContentType.MediaSubtype.ToLowerInvariant();
				foreach(MimeEntity mimeEntityPart in multipart) {
					AddPart(dictTexts,mimeEntityPart,kind,ref count);
				}
				return;
			}
			if(mimeEntity==null) {
				return;
			}
			string name=PART+(++count).ToString(CultureInfo.InvariantCulture)+".";
			dictTexts[name+"Type"]=mimeEntity.ContentType.MimeType.ToLowerInvariant()+(inside=="" ? "" : " of "+inside);
			if(mimeEntity.ContentDisposition?.Disposition is string disposition && disposition!="") {
				dictTexts[name+"Disposition"]=disposition.ToLowerInvariant();
			}
			string fileName=mimeEntity.ContentDisposition?.FileName??mimeEntity.ContentType.Name??"";
			if(fileName!="") {
				dictTexts[name+"FileName"]=fileName;
			}
			if(mimeEntity is TextPart textPart && !mimeEntity.IsAttachment) {
				//The end of a line, and what is after the last one, is the way's.
				dictTexts[name+"Text"]=textPart.Text.Replace("\r\n","\n").TrimEnd('\n').Replace("\n","\\n");
				return;
			}
			if(mimeEntity is MimePart mimePart && mimePart.Content!=null) {
				using MemoryStream memoryStream=new MemoryStream();
				mimePart.Content.DecodeTo(memoryStream);
				dictTexts[name+"Content"]=FileWatcher.Describe(memoryStream.ToArray());
			}
		}
	}

	///<summary>What the two sides sent, one after the other as they were sent.</summary>
	public static class MailComparer {
		///<summary>In Difference.Table.</summary>
		public const string TABLE="mail";
		private const string NO_MESSAGE="no message";

		public static List<Difference> Compare(IReadOnlyList<MailFound> listDirect,IReadOnlyList<MailFound> listRouted) {
			List<Difference> listDifferences=new List<Difference>();
			for(int i=0;i<Math.Max(listDirect.Count,listRouted.Count);i++) {
				if(i>=listDirect.Count || i>=listRouted.Count) {
					listDifferences.Add(new Difference(DifferenceKind.File,TABLE,"","","",i<listDirect.Count ? listDirect[i].ToString() : NO_MESSAGE,i<listRouted.Count ? listRouted[i].ToString() : NO_MESSAGE));
					continue;
				}
				IReadOnlyDictionary<string,string> dictDirect=listDirect[i].Texts;
				IReadOnlyDictionary<string,string> dictRouted=listRouted[i].Texts;
				foreach(string name in dictDirect.Keys.Union(dictRouted.Keys).OrderBy(x => x,StringComparer.Ordinal)) {
					string direct=dictDirect.TryGetValue(name,out string? valueDirect) ? valueDirect : "(none)";
					string routed=dictRouted.TryGetValue(name,out string? valueRouted) ? valueRouted : "(none)";
					if(direct!=routed) {
						listDifferences.Add(new Difference(DifferenceKind.File,TABLE,name,"","",direct,routed));
					}
				}
			}
			return listDifferences;
		}

		///<summary>With the areas on the API the program itself sends nothing.</summary>
		public static Difference SentByTheProgram(MailFound mailFound) {
			return new Difference(DifferenceKind.File,TABLE,"","","","","The program sent it itself, past the API: "+mailFound);
		}
	}
}
