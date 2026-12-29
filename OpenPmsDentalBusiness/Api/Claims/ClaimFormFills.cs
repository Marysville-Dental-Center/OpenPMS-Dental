// READS-RD6 (docs/port-notes/READS-RD6.md, part 2): the claim forms of claims, filled by the OpenPMS API (fillClaimForms) and drawn by the program: Edit Claim's Preview and Print, Insurance Claims' and the
// next insurance question's Print. logClaimFormOutput enters in the security log what was made of one.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json.Nodes;
using CodeBase;
using DbClaimForm=OpenPmsDentalBusiness.ClaimForm;
using DbClaimFormItem=OpenPmsDentalBusiness.ClaimFormItem;

namespace OpenPmsDentalBusiness.Api.ClaimsArea {
	///<summary>What was made of a claim's form, as logClaimFormOutput takes it.</summary>
	public enum ClaimFormOutput {
		///<summary>Edit Claim showed it.</summary>
		Previewed,
		///<summary>Printed from Edit Claim.</summary>
		Printed,
		///<summary>Printed from the window that shows it.</summary>
		PrintedFromPreview,
	}

	///<summary>One claim, ready to be drawn, or why it is not.</summary>
	public sealed class ClaimFormFilledIn {
		public long ClaimNum { get; }
		///<summary>Null: refused.</summary>
		public DbClaimForm? Form { get; }
		///<summary>For each page a text for each of the form's Items.</summary>
		public IReadOnlyList<string[]> ListPages { get; }
		///<summary>For staff. Empty: the claim is filled.</summary>
		public string TextRefused { get; }

		public ClaimFormFilledIn(long claimNum,DbClaimForm claimForm,IReadOnlyList<string[]> listPages) {
			ClaimNum=claimNum;
			Form=claimForm;
			ListPages=listPages;
			TextRefused="";
		}

		public ClaimFormFilledIn(long claimNum,string textRefused) {
			ClaimNum=claimNum;
			ListPages=new List<string[]>();
			TextRefused=textRefused;
		}
	}

	public static class ClaimFormFills {
		///<summary>The most that one question takes.</summary>
		public const int ClaimsMax=200;
		private const string CodeTooLarge="too_large";

		public static ApiCall MakeCall(IEnumerable<long> claimNums) {
			return new ApiCall(ApiOperations.FillClaimForms) { Body=new JsonObject { ["ClaimNums"]=new JsonArray(claimNums.Select(x => (JsonNode?)JsonValue.Create(x)).ToArray()) } };
		}

		///<summary>By ClaimNum, each once, filled or refused. Waits for the answer; throws ApiException.</summary>
		public static Dictionary<long,ClaimFormFilledIn> Read(IEnumerable<long> claimNums) {
			List<long> listClaimNums=claimNums.Distinct().ToList();
			Dictionary<long,ClaimFormFilledIn> dictionaryFilled=new Dictionary<long,ClaimFormFilledIn>();
			for(int i=0;i<listClaimNums.Count;i+=ClaimsMax) {
				ReadSome(listClaimNums.GetRange(i,Math.Min(ClaimsMax,listClaimNums.Count-i)),dictionaryFilled);
			}
			return dictionaryFilled;
		}

		private static void ReadSome(List<long> listClaimNums,Dictionary<long,ClaimFormFilledIn> dictionaryFilled) {
			JsonObject jsonObject;
			try {
				jsonObject=SetupLists.SetupListCalls.Send<JsonObject>(MakeCall(listClaimNums)).Value!;
			}
			catch(ApiException ex) when(ex.Status==422 && ex.Code==CodeTooLarge && listClaimNums.Count>1) {
				int countHalf=listClaimNums.Count/2;
				ReadSome(listClaimNums.GetRange(0,countHalf),dictionaryFilled);
				ReadSome(listClaimNums.GetRange(countHalf,listClaimNums.Count-countHalf),dictionaryFilled);
				return;
			}
			foreach(ClaimFormFilledIn claimFormFilledIn in new ClaimFormsAnswer(listClaimNums,jsonObject).ListClaims) {
				dictionaryFilled.Add(claimFormFilledIn.ClaimNum,claimFormFilledIn);
			}
		}

		///<summary>Enters it in the security log. A failure goes to the program's log and stops nothing: for a print, the paper is out, and the claim has to be marked. dateTimeEditBefore: the claim's last
		///change before the window saved it; null for the one that it has now.</summary>
		public static void LogOutput(long claimNum,ClaimFormOutput claimFormOutput,DateTime? dateTimeEditBefore=null) {
			JsonObject jsonObject=new JsonObject { ["Kind"]=claimFormOutput.ToString() };
			string? textEditBefore=dateTimeEditBefore==null ? null : PracticeClock.ToApiText(dateTimeEditBefore.Value);
			if(textEditBefore!=null) {
				jsonObject["SecDateTEdit"]=textEditBefore;
			}
			try {
				SetupLists.SetupListCalls.Send<ApiEmpty>(new ApiCall(ApiOperations.LogClaimFormOutput) { PathValues=SetupLists.SetupListCalls.Path("ClaimNum",claimNum),Body=jsonObject });
			}
			catch(ApiException ex) {
				ApiLog.Write("The security log has no entry for claim "+claimNum.ToString(CultureInfo.InvariantCulture)+" ("+claimFormOutput.ToString()+"): "+ex.ToLogLine());
			}
		}
	}

	///<summary>An answer of fillClaimForms.</summary>
	public sealed class ClaimFormsAnswer:ClaimAnswer {
		///<summary>In the order asked.</summary>
		public IReadOnlyList<ClaimFormFilledIn> ListClaims { get; }

		///<summary>Throws ApiException when something is missing: a claim that is neither filled nor refused, a form, or a text of one of its items.</summary>
		public ClaimFormsAnswer(IReadOnlyList<long> listClaimNums,JsonObject jsonObject):base(ApiOperations.FillClaimForms) {
			Dictionary<long,DbClaimForm> dictionaryForms=new Dictionary<long,DbClaimForm>();
			foreach(JsonObject jsonObjectForm in ReadList(jsonObject,"Forms")) {
				DbClaimForm claimForm=ReadForm(ReadFacts<ClaimFormWhole>(jsonObjectForm,"Forms"));
				dictionaryForms[claimForm.ClaimFormNum]=claimForm;
			}
			Dictionary<long,ClaimFormFilledIn> dictionaryClaims=new Dictionary<long,ClaimFormFilledIn>();
			foreach(JsonObject jsonObjectClaim in ReadList(jsonObject,"Claims")) {
				long claimNum=ReadFacts<long>(Need(jsonObjectClaim,"ClaimNum"),"ClaimNum");
				if(!dictionaryForms.TryGetValue(ReadKey(jsonObjectClaim,"ClaimFormNum"),out DbClaimForm? claimForm)) {
					throw MakeInvalid("ClaimFormNum");
				}
				List<string[]> listPages=ReadFacts<List<string[]>>(Need(jsonObjectClaim,"Pages"),"Pages");
				if(listPages.Count==0 || listPages.Any(x => x==null || x.Length!=claimForm.Items.Count || x.Any(y => y==null))) {
					throw MakeInvalid("Pages");
				}
				dictionaryClaims[claimNum]=new ClaimFormFilledIn(claimNum,claimForm,listPages);
			}
			foreach(JsonObject jsonObjectRefused in ReadList(jsonObject,"Refused")) {
				long claimNum=ReadFacts<long>(Need(jsonObjectRefused,"ClaimNum"),"ClaimNum");
				dictionaryClaims[claimNum]=new ClaimFormFilledIn(claimNum,GetTextRefused(ReadFacts<string>(Need(jsonObjectRefused,"Reason"),"Reason")));
			}
			ListClaims=listClaimNums.Select(x => dictionaryClaims.TryGetValue(x,out ClaimFormFilledIn? claimFormFilledIn) ? claimFormFilledIn! : throw MakeInvalid("Claims")).ToList();
		}

		private static string GetTextRefused(string reason) {
			switch(reason) {
				case "not_found":
					return Lans.g("FormClaimPrint","The claim does not exist any more: it was deleted.");
				case "patient_gone":
					return Lans.g("FormClaimPrint",OpenPmsDentalBusiness.Claims.MESSAGE_PATIENT_GONE);
				case "no_claim_form":
					return Lans.g("FormClaimPrint","The claim has no claim form. Choose one in its insurance plan, or in the claim.");
				default:
					return Lans.g("FormClaimPrint","The OpenPMS API cannot fill the claim's form.");
			}
		}

		private DbClaimForm ReadForm(ClaimFormWhole claimFormWhole) {
			return new DbClaimForm {
				ClaimFormNum=Needed(claimFormWhole.ClaimFormNum,"ClaimFormNum"),
				Description=claimFormWhole.Description??"",
				FontName=claimFormWhole.FontName??throw MakeInvalid("FontName"),
				FontSize=(float)Needed(claimFormWhole.FontSize,"FontSize"),
				PrintImages=Needed(claimFormWhole.PrintImages,"PrintImages"),
				OffsetX=Needed(claimFormWhole.OffsetX,"OffsetX"),
				OffsetY=Needed(claimFormWhole.OffsetY,"OffsetY"),
				Width=Needed(claimFormWhole.Width,"Width"),
				Height=Needed(claimFormWhole.Height,"Height"),
				Items=(claimFormWhole.Items??throw MakeInvalid("Items")).Select(x => new DbClaimFormItem {
					ClaimFormItemNum=Needed(x.ClaimFormItemNum,"ClaimFormItemNum"),
					ClaimFormNum=claimFormWhole.ClaimFormNum!.Value,
					ImageFileName=x.ImageFileName??"",
					FieldName=x.FieldName??"",
					FormatString=x.FormatString??"",
					XPos=(float)Needed(x.XPos,"XPos"),
					YPos=(float)Needed(x.YPos,"YPos"),
					Width=(float)Needed(x.Width,"Width"),
					Height=(float)Needed(x.Height,"Height"),
				}).ToList(),
			};
		}

		private T Needed<T>(T? value,string name) where T:struct {
			return value??throw MakeInvalid(name);
		}
	}
}
