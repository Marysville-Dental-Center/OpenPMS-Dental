// MA-ROUTE-LEDGER (docs/specs/api-ledger.md, 4.15 to 4.20): payment plans through the OpenPMS API: the saves of both plan windows, closing, deleting, a dynamic plan's production and charges,
// the overcharged plans, Close Payment Plans, and the signature. There is no plan before it is saved. A dynamic plan's charges are the API's own work: the program sends none. The API writes the
// plan, its charges and links, the adjustments and transfers that go with it and the security log, and works out the aging.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Text.Json.Nodes;
using CodeBase;
using OpenPmsDentalBusiness.Api.Rows;
using OpenPmsDentalBusiness.Api.SetupLists;

namespace OpenPmsDentalBusiness.Api.Ledger {
	using Adjustment=OpenPmsDentalBusiness.Adjustment;
	using PayPlan=OpenPmsDentalBusiness.PayPlan;
	using PayPlanCharge=OpenPmsDentalBusiness.PayPlanCharge;
	using PayPlanLink=OpenPmsDentalBusiness.PayPlanLink;

	///<summary>A plan with its charges and links as they are stored.</summary>
	public sealed class PayPlanStored {
		public PayPlan PayPlanCur { get; }
		public List<PayPlanCharge> ListCharges { get; }
		public List<PayPlanLink> ListLinks { get; }

		public PayPlanStored(PayPlan payPlan,List<PayPlanCharge> listCharges,List<PayPlanLink> listLinks) {
			PayPlanCur=payPlan;
			ListCharges=listCharges;
			ListLinks=listLinks;
		}
	}

	///<summary>How far the Fix of the Overcharged Payment Plans report came. The API takes 100 items at a time, so a refusal, or no answer, may come after some of them were done.</summary>
	public sealed class OverchargedOffset {
		///<summary>How many items there were.</summary>
		public int Count { get; internal set; }
		///<summary>How many of them the API has answered for.</summary>
		public int CountDone { get; internal set; }
		///<summary>How many of these got no offset, because they are no longer overcharged or are being saved by someone else.</summary>
		public int CountNotOffset { get; internal set; }

		///<summary>What staff are told once the list has been read again; "" for nothing. A refusal has been shown already in its own words.</summary>
		public string GetText() {
			List<string> listTexts=new List<string>();
			if(CountDone>0 && CountDone<Count) {
				listTexts.Add(CountDone+" "+Lans.g("FormRpDPPOvercharged","of the items were done before it stopped.")+" "
					+Lans.g("FormRpDPPOvercharged","The list shows what is still overcharged: click Fix again to go on."));
			}
			if(CountNotOffset>0) {
				listTexts.Add(CountNotOffset+" "+Lans.g("FormRpDPPOvercharged","of the items got no offset: they are not overcharged any more, or their plan is being saved by someone else."));
			}
			return string.Join("\r\n",listTexts);
		}
	}

	///<summary>What one of the two plan windows saves.</summary>
	public sealed class PayPlanToSave {
		public PayPlan PayPlanCur { get; }
		///<summary>The plan as the window read it; null for a new one.</summary>
		public PayPlan? PayPlanOld { get; }
		///<summary>The older window: every charge the plan has after the save, and those it had when the window read it.</summary>
		public List<PayPlanCharge> ListCharges { get; set; }=new List<PayPlanCharge>();
		public List<PayPlanCharge> ListChargesOld { get; set; }=new List<PayPlanCharge>();
		public long ProvNum { get; set; }
		public long ClinicNum { get; set; }
		///<summary>The older window: the amounts of the new adjustments that go to the account.</summary>
		public List<Adjustment> ListAdjustments { get; set; }=new List<Adjustment>();
		///<summary>The schedule was made anew, recalculated or cleared, so charges with payments may be left out.</summary>
		public bool IsNewSchedule { get; set; }
		///<summary>The dynamic window: all production on the plan.</summary>
		public List<PayPlanLink> ListLinks { get; set; }=new List<PayPlanLink>();
		///<summary>The dynamic window: the overridden amount of each stored link as the window read it, by PayPlanLinkNum. ListLinks has them as they are edited.</summary>
		public IReadOnlyDictionary<long,double> DictOverridesRead { get; set; }=new Dictionary<long,double>();
		///<summary>The dynamic window: the production of a link as its list shows it, "" when it does not know it. For a message.</summary>
		public Func<PayPlanLink,string> FuncDescribe { get; set; }=x => "";
		///<summary>The dynamic window's Locked box.</summary>
		public bool IsLocked { get; set; }
		///<summary>Close Plan: closes it in the same save.</summary>
		public bool IsClosing { get; set; }
		public List<string> ListAnswered { get; }=new List<string>();
		///<summary>The version that the window read through the API, "" when it read the database (LedgerCalls.Save).</summary>
		public string ETagShown { get; set; }="";

		public PayPlanToSave(PayPlan payPlan,PayPlan? payPlanOld) {
			PayPlanCur=payPlan;
			PayPlanOld=payPlanOld;
		}
	}

	public static class PayPlanSaves {
		///<summary>What a refusal calls what someone else changed.</summary>
		public const string What="payment plan";
		private const string LAN="PayPlanSaves";
		//The questions the program's windows ask before they save.
		public const string CodeAmountsDiffer="amounts_differ";
		public const string CodeCollectionsSuspended="collections_suspended";

		#region Save
		///<summary>The window for insurance payment plans and older patient plans.</summary>
		public static PayPlanStored SaveStatic(PayPlanToSave payPlanToSave,Func<ApiQuestion,string?>? funcAsk) {
			PayPlan payPlan=payPlanToSave.PayPlanCur;
			bool isInsurance=payPlan.PlanNum!=0;
			JsonObject body=ToTerms(payPlanToSave);
			body["Guarantor"]=payPlan.Guarantor;
			body["PlanNum"]=payPlan.PlanNum;
			body["InsSubNum"]=payPlan.InsSubNum;
			body["ProvNum"]=payPlanToSave.ProvNum;
			body["ClinicNum"]=LedgerCalls.ToClinic(payPlanToSave.ClinicNum);
			body["PaySchedule"]=payPlan.PaySchedule.ToString();
			body["NumberOfPayments"]=payPlan.NumberOfPayments;
			body["PayAmt"]=PaymentSaves.ToMoney(payPlan.PayAmt);
			if(isInsurance) {
				body["CompletedAmt"]=PaymentSaves.ToMoney(payPlan.CompletedAmt);
			}
			body["Charges"]=new JsonArray(payPlanToSave.ListCharges.Where(x => !isInsurance || x.ChargeType==PayPlanChargeType.Debit).Select(x => (JsonNode?)ToCharge(x)).ToArray());
			if(payPlanToSave.ListAdjustments.Count>0) {
				body["Adjustments"]=new JsonArray(payPlanToSave.ListAdjustments.Select(x => (JsonNode?)new JsonObject { ["AdjAmt"]=PaymentSaves.ToMoney(x.AdjAmt) }).ToArray());
			}
			if(payPlanToSave.IsNewSchedule) {
				body["IsNewSchedule"]=true;
			}
			return Save(ApiOperations.SaveStaticPayPlan,payPlanToSave,body,funcAsk,payPlanStored => {
				//The window sends every charge: one that somebody else added would be deleted, one they changed changed back.
				HashSet<string> hashSetCharges=new HashSet<string>(payPlanToSave.ListChargesOld.Select(ToText),StringComparer.Ordinal);
				bool isUnchanged=hashSetCharges.SetEquals(payPlanStored.ListCharges.Select(ToText))
					&& (!isInsurance || CodeBase.CompareDouble.IsEqual(payPlanStored.PayPlanCur.CompletedAmt,payPlanToSave.PayPlanOld!.CompletedAmt));
				List<string> listChanged=GetProviderAndClinicChanged(payPlanToSave,payPlanStored);
				return (isUnchanged && listChanged.Count==0,listChanged);
			});
		}

		///<summary>The save puts its provider and its clinic on every charge of the plan. Compared with those that the charges had when the window read them, not with its boxes, which show the first charge's. In words for staff.</summary>
		private static List<string> GetProviderAndClinicChanged(PayPlanToSave payPlanToSave,PayPlanStored payPlanStored) {
			long clinicNum=LedgerCalls.ToClinic(payPlanToSave.ClinicNum);
			bool isProvider=false;
			bool isClinic=false;
			foreach(PayPlanCharge payPlanCharge in payPlanStored.ListCharges) {
				PayPlanCharge? payPlanChargeRead=payPlanToSave.ListChargesOld.Find(x => x.PayPlanChargeNum==payPlanCharge.PayPlanChargeNum);
				if(payPlanChargeRead==null) {
					continue;//told already
				}
				isProvider|=payPlanCharge.ProvNum!=payPlanChargeRead.ProvNum && payPlanCharge.ProvNum!=payPlanToSave.ProvNum;
				isClinic|=payPlanCharge.ClinicNum!=payPlanChargeRead.ClinicNum && payPlanCharge.ClinicNum!=clinicNum;
			}
			List<string> listChanged=new List<string>();
			if(isProvider) {
				listChanged.Add(Lans.g(LAN,"Provider"));
			}
			if(isClinic) {
				listChanged.Add(Lans.g(LAN,"Clinic"));
			}
			return listChanged;
		}

		///<summary>The dynamic plan's window. Its new links get the numbers that they are stored with: the next save sends them as the same ones, also when the plan could not be read again in between.</summary>
		public static PayPlanStored SaveDynamic(PayPlanToSave payPlanToSave,Func<ApiQuestion,string?>? funcAsk) {
			PayPlan payPlan=payPlanToSave.PayPlanCur;
			JsonObject body=ToTerms(payPlanToSave);
			if(payPlan.Guarantor!=0) {
				body["Guarantor"]=payPlan.Guarantor;
			}
			body["DatePayPlanStart"]=PaymentSaves.ToDate(payPlan.DatePayPlanStart);
			body["ChargeFrequency"]=payPlan.ChargeFrequency.ToString();
			body["PayAmt"]=PaymentSaves.ToMoney(payPlan.PayAmt);
			body["DynamicPayPlanTPOption"]=payPlan.DynamicPayPlanTPOption.ToString();
			body["IsLocked"]=payPlanToSave.IsLocked;
			body["Links"]=new JsonArray(payPlanToSave.ListLinks.Select(x => (JsonNode?)ToLink(x)).ToArray());
			PayPlanStored payPlanStoredNow=Save(ApiOperations.SaveDynamicPayPlan,payPlanToSave,body,funcAsk,payPlanStored => {
				List<string> listChanged=GetProductionChanged(payPlanToSave,payPlanStored);
				listChanged.AddRange(GetOverridesChanged(payPlanToSave,payPlanStored));
				return (listChanged.Count==0,listChanged);
			});
			TakeLinks(payPlanToSave.ListLinks,payPlanStoredNow.ListLinks);
			return payPlanStoredNow;
		}

		///<summary>listLinks: the window's, which its list of the production has too. A stored link is taken once, by what it is of.</summary>
		private static void TakeLinks(List<PayPlanLink> listLinks,List<PayPlanLink> listLinksStored) {
			List<PayPlanLink> listLinksNew=listLinksStored.FindAll(x => !listLinks.Exists(y => y.PayPlanLinkNum==x.PayPlanLinkNum));
			foreach(PayPlanLink payPlanLink in listLinks.FindAll(x => x.PayPlanLinkNum==0)) {
				PayPlanLink? payPlanLinkStored=listLinksNew.Find(x => x.LinkType==payPlanLink.LinkType && x.FKey==payPlanLink.FKey);
				if(payPlanLinkStored==null) {
					continue;//the next save says that it is not there
				}
				listLinksNew.Remove(payPlanLinkStored);
				payPlanLink.PayPlanLinkNum=payPlanLinkStored.PayPlanLinkNum;
				payPlanLink.PayPlanNum=payPlanLinkStored.PayPlanNum;
				payPlanLink.SecDateTEntry=payPlanLinkStored.SecDateTEntry;
			}
		}

		///<summary>The window takes production off only by RemoveProduction, after which its list is without it: a stored link that it does not have was added by somebody else, and would be deleted, and one that it has and is
		///not stored was taken off by somebody else, and would come back.</summary>
		private static List<string> GetProductionChanged(PayPlanToSave payPlanToSave,PayPlanStored payPlanStored) {
			List<string> listChanged=payPlanToSave.ListLinks.FindAll(x => x.PayPlanLinkNum!=0 && !payPlanStored.ListLinks.Exists(y => y.PayPlanLinkNum==x.PayPlanLinkNum))
				.ConvertAll(x => GetProductionText(payPlanToSave,x)+": "+Lans.g(LAN,"taken off the plan"));
			if(payPlanStored.ListLinks.Exists(x => !payPlanToSave.ListLinks.Exists(y => y.PayPlanLinkNum==x.PayPlanLinkNum))) {
				listChanged.Add(Lans.g(LAN,"Production")+": "+Lans.g(LAN,"added to the plan"));
			}
			return listChanged;
		}

		private static string GetProductionText(PayPlanToSave payPlanToSave,PayPlanLink payPlanLink) {
			string text=payPlanToSave.FuncDescribe(payPlanLink);
			return text=="" ? Lans.g(LAN,"Production") : text;
		}

		///<summary>The overridden amounts that are stored otherwise than the window read them, and than it saves now, in words for staff. Refused also when only somebody else changed one: the total, the schedule and what
		///is signed in the window were made with the amount that it shows.</summary>
		private static List<string> GetOverridesChanged(PayPlanToSave payPlanToSave,PayPlanStored payPlanStored) {
			List<string> listChanged=new List<string>();
			foreach(PayPlanLink payPlanLinkStored in payPlanStored.ListLinks) {
				PayPlanLink? payPlanLink=payPlanToSave.ListLinks.Find(x => x.PayPlanLinkNum==payPlanLinkStored.PayPlanLinkNum);
				if(payPlanLink==null || !payPlanToSave.DictOverridesRead.TryGetValue(payPlanLinkStored.PayPlanLinkNum,out double amountRead)
					|| CompareDouble.IsEqual(payPlanLinkStored.AmountOverride,amountRead) || CompareDouble.IsEqual(payPlanLinkStored.AmountOverride,payPlanLink.AmountOverride))
				{
					continue;
				}
				listChanged.Add(GetProductionText(payPlanToSave,payPlanLink)+", "+string.Format(Lans.g(LAN,"Amount Override: {0} now, {1} in this window"),payPlanLinkStored.AmountOverride.ToStringNetFx("n"),payPlanLink.AmountOverride.ToStringNetFx("n")));
			}
			return listChanged;
		}

		private static JsonObject ToTerms(PayPlanToSave payPlanToSave) {
			PayPlan payPlan=payPlanToSave.PayPlanCur;
			JsonObject body=new JsonObject();
			if(payPlanToSave.PayPlanOld!=null) {
				body["PayPlanNum"]=payPlanToSave.PayPlanOld.PayPlanNum;
			}
			body["PatNum"]=payPlan.PatNum;
			body["PayPlanDate"]=PaymentSaves.ToDate(payPlan.PayPlanDate);
			body["APR"]=(decimal)payPlan.APR;
			body["DownPayment"]=PaymentSaves.ToMoney(payPlan.DownPayment);
			body["DateInterestStart"]=payPlan.DateInterestStart.Year<1880 ? null : PaymentSaves.ToDate(payPlan.DateInterestStart);
			body["Note"]=VendorDirect.CardNote.WithoutCardNumbers(payPlan.Note,null);
			body["PlanCategory"]=payPlan.PlanCategory;
			body["SheetDefNum"]=payPlan.SheetDefNum;
			if(payPlanToSave.IsClosing) {
				body["Close"]=true;
			}
			else if(payPlanToSave.PayPlanOld!=null && payPlanToSave.PayPlanOld.IsClosed && !payPlan.IsClosed) {
				body["IsClosed"]=false;
			}
			foreach(string code in payPlanToSave.ListAnswered) {
				LedgerCalls.SetAnswer(body,code,LedgerCalls.Yes);
			}
			return body;
		}

		///<summary>funcCompare: whether the stored charges or links are the ones the window read, and what is another now, in words for staff, where there are some.</summary>
		private static PayPlanStored Save(ApiOperation apiOperation,PayPlanToSave payPlanToSave,JsonObject body,Func<ApiQuestion,string?>? funcAsk,
			Func<PayPlanStored,(bool isUnchanged,List<string> listChanged)> funcCompare)
		{
			PayPlan? payPlanOld=payPlanToSave.PayPlanOld;
			JsonObject jsonObject=LedgerCalls.Save<JsonObject>(payPlanToSave.PayPlanCur,apiOperation,body,funcAsk,null,
				payPlanOld==null ? (Func<string>?)null : () => {
					(PayPlanStored payPlanStored,string eTag)=Read(payPlanOld.PayPlanNum);
					(bool isUnchanged,List<string> listChanged)=funcCompare(payPlanStored);
					if(LedgerCalls.GetChanged(payPlanStored.PayPlanCur,payPlanOld).Count>0 || !isUnchanged) {
						throw SetupListCalls.MakeChangedElsewhere(apiOperation,What,listChanged);
					}
					return eTag;
				},isCreating:payPlanOld==null,what:What,eTagShown:payPlanOld==null ? "" : payPlanToSave.ETagShown).Value!;
			PayPlanStored payPlanStoredNow=ToStored(jsonObject,apiOperation);
			LedgerCalls.TakeStored(payPlanToSave.PayPlanCur,payPlanStoredNow.PayPlanCur);
			payPlanToSave.PayPlanCur.IsNew=false;
			return payPlanStoredNow;
		}

		private static JsonObject ToCharge(PayPlanCharge payPlanCharge) {
			JsonObject jsonObject=new JsonObject();
			if(payPlanCharge.PayPlanChargeNum!=0) {
				jsonObject["PayPlanChargeNum"]=payPlanCharge.PayPlanChargeNum;
			}
			jsonObject["ChargeType"]=payPlanCharge.ChargeType.ToString();
			jsonObject["ChargeDate"]=IsUndated(payPlanCharge) ? null : PaymentSaves.ToDate(payPlanCharge.ChargeDate);
			jsonObject["Principal"]=PaymentSaves.ToMoney(payPlanCharge.Principal);
			jsonObject["Interest"]=PaymentSaves.ToMoney(payPlanCharge.Interest);
			if(payPlanCharge.IsDownPayment) {
				jsonObject["IsDownPayment"]=true;//its note says so, in the API's words
			}
			else {
				jsonObject["Note"]=VendorDirect.CardNote.WithoutCardNumbers(payPlanCharge.Note,null);
			}
			jsonObject["ProcNum"]=PaymentSaves.ToKey(payPlanCharge.ProcNum);
			return jsonObject;
		}

		///<summary>The credit of a procedure that is not completed: the program dates it at the end of time.</summary>
		private static bool IsUndated(PayPlanCharge payPlanCharge) {
			return payPlanCharge.ChargeDate.Date==DateTime.MaxValue.Date || payPlanCharge.ChargeDate.Year<1880;
		}

		///<summary>A charge as a save sends it, to compare two.</summary>
		private static string ToText(PayPlanCharge payPlanCharge) {
			return ToCharge(payPlanCharge).ToJsonString();
		}

		private static JsonObject ToLink(PayPlanLink payPlanLink) {
			JsonObject jsonObject=new JsonObject();
			if(payPlanLink.PayPlanLinkNum!=0) {
				jsonObject["PayPlanLinkNum"]=payPlanLink.PayPlanLinkNum;
			}
			jsonObject["LinkType"]=payPlanLink.LinkType.ToString();
			jsonObject["FKey"]=payPlanLink.FKey;
			jsonObject["AmountOverride"]=PaymentSaves.ToMoney(payPlanLink.AmountOverride);
			return jsonObject;
		}

		internal static PayPlanStored ToStored(JsonObject jsonObject,ApiOperation apiOperation) {
			List<PayPlanCharge> listCharges=LedgerCalls.ToRows<PayPlanCharge>(jsonObject["Charges"],apiOperation);
			foreach(PayPlanCharge payPlanCharge in listCharges.Where(x => x.ChargeType==PayPlanChargeType.Credit && IsUndated(x))) {
				payPlanCharge.ChargeDate=DateTime.MaxValue.Date;
			}
			return new PayPlanStored(LedgerCalls.ToRow<PayPlan>(jsonObject["PayPlan"],apiOperation),listCharges,LedgerCalls.ToRows<PayPlanLink>(jsonObject["Links"],apiOperation));
		}

		///<summary>The plan with its charges and links as they are stored now, with the ETag that every save of the plan takes.</summary>
		public static (PayPlanStored payPlanStored,string eTag) Read(long payPlanNum) {
			ApiOperation apiOperation=ApiOperations.GetPayPlanWhole;
			ApiResponse<JsonObject> apiResponse=LedgerCalls.Read<JsonObject>(apiOperation,LedgerCalls.Path("PayPlanNum",payPlanNum));
			if(apiResponse.ETag=="") {
				throw ApiRowValues.MakeInvalidAnswer(apiOperation.OperationId,"its ETag");
			}
			return (ToStored(apiResponse.Value!,apiOperation),apiResponse.ETag);
		}
		#endregion Save

		///<summary>Delete of both plan windows. isCanceled: a new plan that was stored to be printed or signed, and whose window is then closed without saving: its adjustments go with it.</summary>
		public static void Delete(PayPlan payPlan,PayPlan payPlanOld,bool isCanceled=false,string eTagShown="") {
			ApiOperation apiOperation=ApiOperations.DeletePayPlan;
			LedgerCalls.Delete(payPlan,apiOperation,LedgerCalls.Path("PayPlanNum",payPlanOld.PayPlanNum),() => {
				(PayPlanStored payPlanStored,string eTag)=Read(payPlanOld.PayPlanNum);
				if(LedgerCalls.GetChanged(payPlanStored.PayPlanCur,payPlanOld).Count>0) {
					throw SetupListCalls.MakeChangedElsewhere(apiOperation,What);
				}
				return eTag;
			},What,isCanceled ? ("Canceled","true") : ((string,string)?)null,eTagShown:eTagShown);
		}

		#region Production and charges of a dynamic plan
		///<summary>Takes stored production off the plan. Returns the links that stay because something is paid on them, and the plan's charges and links as they are now.</summary>
		public static (HashSet<long> hashSetNotRemoved,PayPlanStored payPlanStored) RemoveProduction(PayPlan payPlan,List<long> listPayPlanLinkNums,string eTagShown="") {
			ApiOperation apiOperation=ApiOperations.RemovePayPlanProduction;
			JsonObject jsonObject=LedgerCalls.Save<JsonObject>(payPlan,apiOperation,new JsonObject { ["PayPlanLinkNums"]=ToArray(listPayPlanLinkNums) },null,
				LedgerCalls.Path("PayPlanNum",payPlan.PayPlanNum),() => Read(payPlan.PayPlanNum).eTag,what:What,eTagShown:eTagShown).Value!;
			return (ToKeys(jsonObject["NotRemoved"]),ToStored(jsonObject,apiOperation));
		}

		private static JsonArray ToArray(IEnumerable<long> enumerableKeys) {
			return new JsonArray(enumerableKeys.Select(x => (JsonNode?)JsonValue.Create(x)).ToArray());
		}

		private static HashSet<long> ToKeys(JsonNode? jsonNode) {
			return new HashSet<long>((jsonNode as JsonArray??new JsonArray()).Select(x => x!.GetValue<long>()));
		}

		///<summary>Deletes charges. Returns the ones that stay: with a payment, or the down payment's. funcAsk: with PayPlanReckoning the server asks once about all that are paid in part, and nothing was deleted until
		///then.</summary>
		public static List<PayPlanCharge> DeleteCharges(List<PayPlanCharge> listPayPlanCharges,Func<ApiQuestion,string?>? funcAsk=null) {
			PayPlanChargesDeleted payPlanChargesDeleted=LedgerCalls.Save<PayPlanChargesDeleted>(listPayPlanCharges,ApiOperations.DeletePayPlanCharges,
				new JsonObject { ["PayPlanChargeNums"]=ToArray(listPayPlanCharges.Select(x => x.PayPlanChargeNum)) },PayPlanReckoning.IsServed() ? funcAsk : null,what:"charge").Value!;
			HashSet<long> hashSetNotDeleted=new HashSet<long>(payPlanChargesDeleted.NotDeleted.Select(x => x.PayPlanChargeNum));
			return listPayPlanCharges.FindAll(x => hashSetNotDeleted.Contains(x.PayPlanChargeNum));
		}

		///<summary>Edit Payment Plan Charge's Save: what differs from the charge as the window read it.</summary>
		public static void UpdateCharge(PayPlanCharge payPlanCharge,PayPlanCharge payPlanChargeOld,Func<ApiQuestion,string?>? funcAsk=null) {
			List<ApiRowField> listChanged=LedgerCalls.GetChanged(payPlanCharge,payPlanChargeOld);
			if(listChanged.Count==0) {
				return;//the program writes the same row again, without a log line
			}
			ApiOperation apiOperation=ApiOperations.UpdatePayPlanCharge;
			Dictionary<string,long> pathValues=LedgerCalls.Path("PayPlanChargeNum",payPlanChargeOld.PayPlanChargeNum);
			JsonObject jsonObject=LedgerCalls.Save<JsonObject>(payPlanCharge,apiOperation,LedgerCalls.ToBody(payPlanCharge,listChanged),PayPlanReckoning.IsServed() ? funcAsk : null,pathValues,
				() => LedgerCalls.CheckUnchanged(apiOperation,ApiOperations.GetPayPlanCharge,pathValues,payPlanCharge,payPlanChargeOld,"charge"),what:"charge").Value!;
			LedgerCalls.TakeStored(payPlanCharge,LedgerCalls.ToRow<PayPlanCharge>(jsonObject,apiOperation));
		}

		///<summary>Add Charge: the plan's next charge, posted now. payPlanCharge: as staff left it; payPlanChargeNext: as it was projected. listChargesShown: the plan's charges when it was projected: when
		///there are others by now, the next one is another.</summary>
		public static void IssueNext(PayPlan payPlan,PayPlanCharge payPlanCharge,PayPlanCharge payPlanChargeNext,List<PayPlanCharge> listChargesShown,string eTagShown="") {
			ApiOperation apiOperation=ApiOperations.IssueNextPayPlanCharge;
			string[] arrayTaken=new[] { nameof(PayPlanCharge.Principal),nameof(PayPlanCharge.Interest),nameof(PayPlanCharge.Note),nameof(PayPlanCharge.ProvNum),nameof(PayPlanCharge.ClinicNum) };
			JsonObject body=LedgerCalls.ToBody(payPlanCharge,LedgerCalls.GetChanged(payPlanCharge,payPlanChargeNext).Where(x => arrayTaken.Contains(x.Column.Name)));
			body["ChargeDate"]=PaymentSaves.ToDate(payPlanCharge.ChargeDate);
			foreach(string member in new[] { nameof(PayPlanCharge.ProvNum),nameof(PayPlanCharge.ClinicNum) }) {
				if(body.ContainsKey(member) && body[member]==null) {
					body[member]=0;//none
				}
			}
			LedgerCalls.Save<JsonObject>(payPlanCharge,apiOperation,body,null,LedgerCalls.Path("PayPlanNum",payPlan.PayPlanNum),() => {
				(PayPlanStored payPlanStored,string eTag)=Read(payPlan.PayPlanNum);
				if(!new HashSet<long>(payPlanStored.ListCharges.Select(x => x.PayPlanChargeNum)).SetEquals(listChargesShown.Select(x => x.PayPlanChargeNum))) {
					throw SetupListCalls.MakeChangedElsewhere(apiOperation,What);
				}
				return eTag;
			},isCreating:true,what:What,eTagShown:eTagShown,entry:new ApiKeptEntry(GetChargeKey(payPlan.PayPlanNum),Array.Empty<decimal>(),"",apiOperation,
				listNumsBefore:listChargesShown.Select(x => x.PayPlanChargeNum).ToList()),funcIsThere:x => {
					PayPlanCharge? payPlanChargeAnswered=FindIssued(LedgerCalls.ToRows<PayPlanCharge>(x["Charges"],apiOperation),payPlanCharge.ChargeDate,listChargesShown.Select(y => y.PayPlanChargeNum));
					return payPlanChargeAnswered==null || LedgerCalls.IsThere(apiOperation,payPlanChargeAnswered,
						() => Read(payPlan.PayPlanNum).payPlanStored.ListCharges.Find(y => y.PayPlanChargeNum==payPlanChargeAnswered.PayPlanChargeNum)??throw MoneySaves.MakeDeletedSince(apiOperation),
						y => new object?[] { y.ChargeDate.Date,PaymentSaves.ToMoney(y.Principal).ToJsonString(),PaymentSaves.ToMoney(y.Interest).ToJsonString() },
						y => (y.Principal+y.Interest).ToStringNetFx("c")+", "+y.ChargeDate.ToShortDateString());
				});
		}

		///<summary>The charge of that date that was not there before.</summary>
		private static PayPlanCharge? FindIssued(List<PayPlanCharge> listPayPlanCharges,DateTime dateCharge,IEnumerable<long> payPlanChargeNumsBefore) {
			return listPayPlanCharges.Find(x => x.ChargeDate.Date==dateCharge.Date && !payPlanChargeNumsBefore.Contains(x.PayPlanChargeNum));
		}

		private static string GetChargeKey(long payPlanNum) {
			return "nextcharge "+payPlanNum.ToString(System.Globalization.CultureInfo.InvariantCulture);
		}

		///<summary>Before Add Charge: the charge of this plan whose save got no answer, also from an earlier window, and whether it is there now; null when there is none, and nothing is read then. The plan's next charge
		///is another one once it is there, so the same button must not offer that one without a word.</summary>
		public static PayPlanChargeUnanswered? FindUnanswered(long payPlanNum) {
			ApiSession apiSession=LedgerCalls.GetSession();
			ApiOperation apiOperation=ApiOperations.IssueNextPayPlanCharge;
			List<(ApiKeptSave apiKeptSave,DateTimeOffset dateTime)> listUnanswered=apiSession.KeptSaves.GetUnanswered(new object(),new ApiKeptEntry(GetChargeKey(payPlanNum),Array.Empty<decimal>(),"",apiOperation));
			if(listUnanswered.Count==0) {
				return null;
			}
			List<PayPlanCharge> listPayPlanCharges=Read(payPlanNum).payPlanStored.ListCharges;
			PayPlanChargeUnanswered? payPlanChargeUnanswered=null;
			foreach((ApiKeptSave apiKeptSave,DateTimeOffset _) in listUnanswered) {//several when the charge was changed before it was sent again
				DateTime dateCharge=DateTime.ParseExact((string)apiKeptSave.Body["ChargeDate"]!,"yyyy-MM-dd",System.Globalization.CultureInfo.InvariantCulture);
				PayPlanCharge? payPlanCharge=FindIssued(listPayPlanCharges,dateCharge,apiKeptSave.Entry!.ListNumsBefore);
				payPlanChargeUnanswered=new PayPlanChargeUnanswered(apiSession,apiKeptSave,dateCharge,payPlanCharge?.PayPlanChargeNum??0);
				if(payPlanCharge!=null) {
					apiSession.KeptSaves.NoteMoney(apiKeptSave,isSettled:true);
					break;
				}
			}
			return payPlanChargeUnanswered;
		}

		///<summary>Zero Out Charges: every charge of the plan on that date.</summary>
		public static void ZeroCharges(PayPlan payPlan,DateTime chargeDate) {
			LedgerCalls.Save<JsonObject>(payPlan,ApiOperations.ZeroPayPlanCharges,new JsonObject { ["PayPlanNum"]=payPlan.PayPlanNum,["ChargeDate"]=PaymentSaves.ToDate(chargeDate) },null,null,
				() => Read(payPlan.PayPlanNum).eTag,what:What);
		}
		#endregion Production and charges of a dynamic plan

		#region Several plans
		///<summary>The most items that offsetOverchargedPayPlans takes in one request.</summary>
		public const int OFFSET_ITEMS_MAX=100;

		///<summary>The Fix of the Overcharged Payment Plans report: the API works each amount out itself. saved: the window. Items beyond OFFSET_ITEMS_MAX go in requests of their own, one after the
		///other, each with its own key. The first that is refused or gets no answer ends it: what was done before stays done, and offset tells how much that is. Fix again for the list as it is
		///then goes on: an item that has its offset is not overcharged any more, so none is offset twice, also when the answer alone was lost.</summary>
		public static void OffsetOvercharged(object saved,List<(long payPlanNum,PayPlanLinkType linkType,long fKey)> listItems,OverchargedOffset offset) {
			offset.Count=listItems.Count;
			foreach((long payPlanNum,PayPlanLinkType linkType,long fKey)[] arrayItems in listItems.Chunk(OFFSET_ITEMS_MAX)) {
				JsonObject body=new JsonObject { ["Items"]=new JsonArray(arrayItems.Select(x => (JsonNode?)new JsonObject { ["PayPlanNum"]=x.payPlanNum,["LinkType"]=x.linkType.ToString(),
					["FKey"]=x.fKey }).ToArray()) };
				PayPlansOffset payPlansOffset=LedgerCalls.Save<PayPlansOffset>(saved,ApiOperations.OffsetOverchargedPayPlans,body,what:What).Value!;
				offset.CountDone+=arrayItems.Length;
				offset.CountNotOffset+=payPlansOffset.NotOffset.Count;
			}
		}

		///<summary>Close Payment Plans in Setup. Returns how many it closed. Run again after a failure it closes the others: a closed plan is never closed twice.</summary>
		public static long ClosePaid(bool isOlderPlans,bool isInsurancePlans) {
			long countClosed=0;
			long? payPlanNumAfter=null;
			do {
				JsonObject body=new JsonObject { ["OlderPlans"]=isOlderPlans,["InsurancePlans"]=isInsurancePlans };
				if(payPlanNumAfter!=null) {
					body["AfterPayPlanNum"]=payPlanNumAfter.Value;
				}
				PayPlansClosed payPlansClosed=LedgerCalls.Save<PayPlansClosed>(new object(),ApiOperations.ClosePaidPayPlans,body,what:What).Value!;
				countClosed+=payPlansClosed.PayPlanNums.Count;
				if(payPlansClosed.NextAfterPayPlanNum!=null && payPlansClosed.NextAfterPayPlanNum<=(payPlanNumAfter??0)) {
					throw ApiRowValues.MakeInvalidAnswer(ApiOperations.ClosePaidPayPlans.OperationId,"NextAfterPayPlanNum");//it would never end
				}
				payPlanNumAfter=payPlansClosed.NextAfterPayPlanNum;
			} while(payPlanNumAfter!=null);
			return countClosed;
		}
		#endregion Several plans

		#region Signature
		///<summary>The 16 characters a signature of the stored plan is made with. Read when the sheet opens, and sent with the signature: the API refuses a signature when they are others by then.
		///</summary>
		public static string ReadKeyData(long payPlanNum) {
			PayPlanSignatureState payPlanSignatureState=LedgerCalls.Read<PayPlanSignatureState>(ApiOperations.GetPayPlanSignature,LedgerCalls.Path("PayPlanNum",payPlanNum)).Value!;
			return Encoding.ASCII.GetString(Convert.FromBase64String(payPlanSignatureState.KeyText));
		}

		///<summary>What was drawn in the box of the plan's sheet, or that it was cleared; nothing else of the plan is written. keyData: ReadKeyData's when the sheet was opened. The plan gets the
		///signature as the box has it.</summary>
		public static void Sign(PayPlan payPlan,TreatPlanSignBox signBox,string keyData) {
			JsonObject body=new JsonObject();
			bool isTopaz=signBox.FuncGetIsTopaz();
			string signature=signBox.FuncGetSignature(keyData);
			if(signature=="") {
				body["Clear"]=true;
			}
			else {
				body["KeyText"]=Convert.ToBase64String(Encoding.ASCII.GetBytes(keyData));
				(List<List<PointF>>? listStrokes,SizeF sizeBox)=isTopaz ? (null,SizeF.Empty) : signBox.FuncGetStrokes();
				if(isTopaz) {
					body["Device"]=new JsonObject { ["Signature"]=signature };
				}
				else if(listStrokes==null) {
					body["Digital"]=true;
				}
				else {
					body["Strokes"]=new JsonArray(listStrokes.Select(x => (JsonNode?)new JsonArray(x.Select(y => (JsonNode?)new JsonArray(ToCoordinate(y.X),ToCoordinate(y.Y))).ToArray())).ToArray());
					body["BoxWidth"]=(decimal)sizeBox.Width;
					body["BoxHeight"]=(decimal)sizeBox.Height;
				}
			}
			LedgerCalls.Save<JsonObject>(payPlan,ApiOperations.SignPayPlan,body,null,LedgerCalls.Path("PayPlanNum",payPlan.PayPlanNum),() => {
				(PayPlanStored payPlanStored,string eTag)=Read(payPlan.PayPlanNum);
				if(LedgerCalls.GetChanged(payPlanStored.PayPlanCur,payPlan).Count>0) {
					throw SetupListCalls.MakeChangedElsewhere(ApiOperations.SignPayPlan,What);//what was signed is no longer the plan
				}
				return eTag;
			},what:What);
			payPlan.Signature=signature;
			payPlan.SigIsTopaz=signature!="" && isTopaz;
		}

		///<summary>A point just outside the box, which a pen can reach, is on its edge.</summary>
		private static JsonNode ToCoordinate(float value) {
			return JsonValue.Create(Math.Round((decimal)Math.Clamp(value,0f,100000f),1));
		}
		#endregion Signature
	}
}
