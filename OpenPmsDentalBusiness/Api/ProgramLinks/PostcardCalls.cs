// READS-L1 (docs/port-notes/READS-L1.md, "A postcard mailing"): postcards through the OpenPMS API, which makes every call to the vendor: the account, designs, the addresses, the price and the orders.
// This computer gets no key and no secret, and names patients by number only: the server makes the cards from what is stored. While the server's switch for it is off (409 not_by_server) the program
// asks the vendor itself, as without the API.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using CodeBase;
using OpenPmsDentalBusiness.Api.SetupLists;
using OpenPmsDentalBusiness.PostcardMania;

namespace OpenPmsDentalBusiness.Api.ProgramLinks {
	///<summary>Every refusal is thrown as PostcardManiaException, with words for staff, as the vendor's own are.</summary>
	public static class PostcardCalls {
		private const string LAN="FormAdvertisingPostcardsSend";
		public const string CodeNotByServer="not_by_server";
		public const string CodeEstimateEnded="estimate_ended";
		public const string CodeMailingChanged="mailing_changed";
		public const string CodeNotInDoubt="not_in_doubt";
		public const string ReasonOrderInDoubt="order_in_doubt";
		public const string StateSending="Sending";
		public const string StatePlaced="Placed";
		public const string StateRefused="Refused";
		public const string StateInDoubt="InDoubt";
		public const string OutcomeLook="Look";
		public const string OutcomeSendAgain="SendAgain";
		public const string OutcomeNotPlaced="NotPlaced";
		private const string CODE_RUN_GONE="run_gone";
		private const string CODE_VENDOR_REFUSED="vendor_refused";
		///<summary>The server answers within 5 minutes what became of an order.</summary>
		internal static readonly TimeSpan TimeoutOrder=TimeSpan.FromSeconds(330);
		private static readonly TimeSpan _timeoutVendor=TimeSpan.FromSeconds(120);
		private static readonly TimeSpan _waitCheck=TimeSpan.FromSeconds(3);
		///<summary>Refused before anything went to the vendor, though the status is one of a server's failures.</summary>
		private static readonly string[] _arrayCodesNothingSent={ "link_unreachable","postcards_busy","address_not_allowed" };

		internal static AreaCalls Area { get; }=new AreaCalls(ApiArea.ReferenceData,"postcards are");

		public static IReadOnlyList<ApiOperation> Operations { get; }=new[] { ApiOperations.GetPostcards,ApiOperations.TestPostcardAccount,ApiOperations.ListPostcardDesigns,ApiOperations.OpenPostcardDesign,
			ApiOperations.CheckPostcardRecipients,ApiOperations.GetPostcardCheck,ApiOperations.EstimatePostcards,ApiOperations.OrderPostcards,ApiOperations.ListPostcardOrders,ApiOperations.CancelPostcardOrder,
			ApiOperations.ResolvePostcardOrder };

		///<summary>Whether the server is asked first. Sends nothing.</summary>
		public static bool IsOn() {
			return ApiRouting.IsReadInThisBuild(ApiArea.ReferenceData);
		}

		#region The account and its designs
		///<summary>Whether there is an account, what the cards carry, and the orders under way. The vendor isn't asked.</summary>
		public static PostcardsState GetState(long clinicNum) {
			return Read<PostcardsState>(ApiOperations.GetPostcards,Of(clinicNum));
		}

		///<summary>The designs on the account; null when the server doesn't make these calls.</summary>
		public static List<PcmDesign>? GetDesigns(long clinicNum) {
			PostcardDesigns? postcardDesigns=UnlessNotByServer(() => Send<PostcardDesigns>(new ApiCall(ApiOperations.ListPostcardDesigns) { Query=new[] { Of(clinicNum) },Timeout=_timeoutVendor }));
			return postcardDesigns?.Items.Select(ToDesign).ToList();
		}

		private static PcmDesign ToDesign(PostcardDesignsItemsItem item) {
			return new PcmDesign { DesignID=item.DesignID,FriendlyName=item.Name,Size=item.SizeLabel==null ? null : new PcmDesignSize { Label=item.SizeLabel },MailClasses=item.MailClasses,
				ProofFront=item.ProofFront,IsUpload=item.IsUpload,DesignFields=item.UnfilledFields.Select(x => new PcmDesignField { FieldKey=x,Mandatory=true }).ToList() };
		}

		///<summary>The address of the vendor's editor for a design that is there: for the program's own browser window, once, and for no log.</summary>
		public static PcmDesignEditorResponse OpenDesign(long clinicNum,long designID) {
			return OpenDesign(new OpenPostcardDesignRequest { ClinicNum=clinicNum,DesignID=designID });
		}

		///<summary>Makes a design. size: "46" for 4.25 x 6 and so on.</summary>
		public static PcmDesignEditorResponse MakeDesign(long clinicNum,string name,string size) {
			return OpenDesign(new OpenPostcardDesignRequest { ClinicNum=clinicNum,Name=name,Size=size });
		}

		private static PcmDesignEditorResponse OpenDesign(OpenPostcardDesignRequest openPostcardDesignRequest) {
			PostcardDesignEditor postcardDesignEditor=InWords(() => Send<PostcardDesignEditor>(new ApiCall(ApiOperations.OpenPostcardDesign) { Body=openPostcardDesignRequest,IsAnswerSecret=true,
				Timeout=_timeoutVendor }));
			return new PcmDesignEditorResponse { DesignID=postcardDesignEditor.DesignID,Url=postcardDesignEditor.Url };
		}

		///<summary>Signs in anew at the vendor. apiKey, apiSecret: null for the stored one of that clinic. Null when the server doesn't make these calls.</summary>
		public static PcmConnectionResult? TestAccount(long clinicNum,string? apiKey,string? apiSecret,string environment,string childReference) {
			PostcardAccountTested? postcardAccountTested=UnlessNotByServer(() => Send<PostcardAccountTested>(new ApiCall(ApiOperations.TestPostcardAccount) { Timeout=_timeoutVendor,
				Body=new TestPostcardAccountRequest { ClinicNum=clinicNum,ApiKey=apiKey,ApiSecret=apiSecret,Environment=environment,ChildReference=childReference } }));
			return postcardAccountTested==null ? null : new PcmConnectionResult { Environment=postcardAccountTested.Environment,MoneyOnAccount=postcardAccountTested.MoneyOnAccount };
		}
		#endregion The account and its designs

		#region Who gets a card
		///<summary>How many cards these patients make, and who is left out. The vendor isn't asked. listParts: PostcardMailing.Split.</summary>
		public static PostcardRecipients GetRecipients(long clinicNum,List<List<long>> listParts,bool isOneCardPerHousehold) {
			PostcardRecipients postcardRecipientsTotal=new PostcardRecipients();
			foreach(List<long> listPatNums in listParts) {
				ODCancellation.ThrowIfCancellationRequested();
				PostcardRecipients postcardRecipients=InWords(() => Send<PostcardRecipients>(MakeCheck(clinicNum,listPatNums,isOneCardPerHousehold,isAskingVendor:false)));
				postcardRecipientsTotal.Recipients+=postcardRecipients.Recipients;
				postcardRecipientsTotal.OutsideUS+=postcardRecipients.OutsideUS;
				postcardRecipientsTotal.IncompleteAddress+=postcardRecipients.IncompleteAddress;
				postcardRecipientsTotal.SharedCard+=postcardRecipients.SharedCard;
			}
			return postcardRecipientsTotal;
		}

		private static ApiCall MakeCheck(long clinicNum,List<long> listPatNums,bool isOneCardPerHousehold,bool isAskingVendor) {
			return new ApiCall(ApiOperations.CheckPostcardRecipients) { Timeout=_timeoutVendor,
				Body=new CheckPostcardRecipientsRequest { ClinicNum=clinicNum,PatNums=listPatNums,IsOneCardPerHousehold=isOneCardPerHousehold,IsAskingVendor=isAskingVendor } };
		}

		///<summary>Has the vendor check the addresses, which can take minutes. listPatNumsInvalid: everybody who then gets no card. actionProgress: how many addresses of how many are answered.
		///actionWait: waits between two questions.</summary>
		public static PostcardVerifyResult CheckAddresses(long clinicNum,List<List<long>> listParts,bool isOneCardPerHousehold,out List<long> listPatNumsInvalid,Action<int,int>? actionProgress=null,
			Action<TimeSpan>? actionWait=null)
		{
			PostcardVerifyResult postcardVerifyResult=new PostcardVerifyResult();
			listPatNumsInvalid=new List<long>();
			foreach(List<long> listPatNums in listParts) {
				PostcardAddressCheck postcardAddressCheck=InWords(() => CheckPart(clinicNum,listPatNums,isOneCardPerHousehold,actionProgress,actionWait??System.Threading.Thread.Sleep));
				postcardVerifyResult.CountValid+=postcardAddressCheck.ValidAddresses;
				postcardVerifyResult.CountInvalid+=postcardAddressCheck.InvalidAddresses;
				listPatNumsInvalid.AddRange(postcardAddressCheck.InvalidPatNums);
			}
			return postcardVerifyResult;
		}

		private static PostcardAddressCheck CheckPart(long clinicNum,List<long> listPatNums,bool isOneCardPerHousehold,Action<int,int>? actionProgress,Action<TimeSpan> actionWait) {
			for(bool isAgain=false;;isAgain=true) {
				PostcardRecipientsCheck? postcardRecipientsCheck=Send<PostcardRecipients>(MakeCheck(clinicNum,listPatNums,isOneCardPerHousehold,isAskingVendor:true)).Check;
				if(postcardRecipientsCheck==null) {
					throw Rows.ApiRowValues.MakeInvalidAnswer(ApiOperations.CheckPostcardRecipients.OperationId,"Check");
				}
				try {
					while(true) {
						ODCancellation.ThrowIfCancellationRequested();
						PostcardAddressCheck postcardAddressCheck=Send<PostcardAddressCheck>(new ApiCall(ApiOperations.GetPostcardCheck) {
							Query=new[] { new KeyValuePair<string,string>("CheckID",postcardRecipientsCheck.CheckID) } });
						if(postcardAddressCheck.State=="Done") {
							return postcardAddressCheck;
						}
						if(postcardAddressCheck.State=="Failed") {
							throw new PostcardManiaException(GetKind(postcardAddressCheck.Code??""),GetText(postcardAddressCheck.Code??"")??G("The vendor's check of the addresses failed. Try again."));
						}
						actionProgress?.Invoke(postcardAddressCheck.Checked,postcardAddressCheck.Addresses);
						actionWait(_waitCheck);
					}
				}
				catch(ApiException ex) when(ex.Code==CODE_RUN_GONE && !isAgain) {//from before the server's last start: once more, which costs nothing
					ApiLog.Write("READS-L1: the check of a mailing's addresses is begun again: "+ex.ToLogLine());
				}
			}
		}
		#endregion Who gets a card

		#region Orders
		///<summary>The account's newest orders, as the vendor has them.</summary>
		public static List<PcmOrder> GetOrders(long clinicNum,bool isAllClinics) {
			return InWords(() => Send<PostcardVendorOrders>(new ApiCall(ApiOperations.ListPostcardOrders) { Timeout=_timeoutVendor,
				Query=new[] { Of(clinicNum),new KeyValuePair<string,string>("IsAllClinics",isAllClinics ? "true" : "false") } })).Items.Select(ToOrder).ToList();
		}

		private static PcmOrder ToOrder(PostcardVendorOrder postcardVendorOrder) {
			return new PcmOrder { OrderID=postcardVendorOrder.OrderID,BatchID=postcardVendorOrder.BatchID,Status=postcardVendorOrder.Status,OrderDate=GetDate(postcardVendorOrder.OrderDate),
				DesignID=postcardVendorOrder.DesignID,ExtRefNbr=postcardVendorOrder.Reference };
		}

		///<summary>The vendor's day as the orders that this server sent show theirs; what is no such day stays as the vendor wrote it.</summary>
		private static string? GetDate(string? orderDate) {
			return DateTime.TryParseExact(orderDate,"yyyy-MM-dd",CultureInfo.InvariantCulture,DateTimeStyles.None,out DateTime dateTime) ? dateTime.ToShortDateString() : orderDate;
		}

		///<summary>Cancels an order, and returns what the vendor says of it now, which is not "Canceled" when it was too late.</summary>
		public static PcmOrder CancelOrder(long clinicNum,PcmOrder pcmOrder) {
			return ToOrder(InWords(() => Area.Save<PostcardVendorOrder>(pcmOrder,ApiOperations.CancelPostcardOrder,new CancelPostcardOrderRequest { ClinicNum=clinicNum,OrderID=pcmOrder.OrderID },
				timeout:_timeoutVendor).Value!));
		}

		///<summary>Has the server look for an order in doubt, send it again, or take it as not placed. Null when it is no longer in doubt.</summary>
		public static PostcardOrder? Resolve(object saved,long postcardOrderNum,string outcome) {
			return InWords(() => {
				try {
					return Area.Save<PostcardOrder>(saved,ApiOperations.ResolvePostcardOrder,new ResolvePostcardOrderRequest { PostcardOrderNum=postcardOrderNum,Outcome=outcome },timeout:TimeoutOrder).Value!;
				}
				catch(ApiException ex) when(ex.Code==CodeNotInDoubt) {
					return null;
				}
			});
		}
		#endregion Orders

		#region Sending
		private static KeyValuePair<string,string> Of(long clinicNum) {
			return new KeyValuePair<string,string>("ClinicNum",clinicNum.ToString(CultureInfo.InvariantCulture));
		}

		private static T Read<T>(ApiOperation apiOperation,params KeyValuePair<string,string>[] arrayQuery) where T:class {
			return InWords(() => Send<T>(new ApiCall(apiOperation) { Query=arrayQuery }));
		}

		private static T Send<T>(ApiCall apiCall) where T:class {
			return SetupListCalls.Send<T>(apiCall).Value!;
		}

		private static T? UnlessNotByServer<T>(Func<T> func) where T:class {
			return InWords(() => {
				try {
					return func();
				}
				catch(ApiException ex) when(ex.Code==CodeNotByServer) {
					return null;
				}
			});
		}

		///<summary>Without the ApiException inside: ProgressWin would show that one's words.</summary>
		internal static T InWords<T>(Func<T> func) {
			try {
				return func();
			}
			catch(ApiException ex) {
				throw new PostcardManiaException(GetKind(ex.Code),GetText(ex));
			}
		}

		///<summary>Whether the call may have been carried out all the same.</summary>
		internal static bool IsMaybeDone(ApiException apiException) {
			return apiException.IsMaybeDone && !_arrayCodesNothingSent.Contains(apiException.Code);
		}
		#endregion Sending

		#region Words
		internal static string G(string text) {
			return Lans.g(LAN,text);
		}

		private static PostcardManiaErrorKind GetKind(string code) {
			switch(code) {
				case "not_configured": return PostcardManiaErrorKind.NotConfigured;
				case "credentials_refused": return PostcardManiaErrorKind.CredentialsRejected;
				case "link_unreachable": return PostcardManiaErrorKind.Network;
				case "postcards_busy": return PostcardManiaErrorKind.RateLimited;
				case CODE_VENDOR_REFUSED: return PostcardManiaErrorKind.Validation;
				default: return PostcardManiaErrorKind.Other;
			}
		}

		///<summary>The vendor's own reason is for the user, and stands in the problem's detail.</summary>
		internal static bool IsDetailForUser(string operationId,string code) {
			return code==CODE_VENDOR_REFUSED && Operations.Any(x => x.OperationId==operationId);
		}

		///<summary>A refusal in words for staff.</summary>
		public static string GetText(ApiException apiException) {
			if(apiException.Code==CODE_VENDOR_REFUSED && apiException.UserDetail!="") {
				return G("The postcard service refused this:")+" "+apiException.UserDetail;
			}
			return GetText(apiException.Code)??Procs.ProcedureCalls.GetUserText(apiException);
		}

		public static string TextNotByServer => G("The server no longer mails postcards. Close this window and open it again.");

		///<summary>Null for a code that has no words here.</summary>
		private static string? GetText(string code) {
			switch(code) {
				case CodeNotByServer:
					return TextNotByServer;
				case "link_off":
					return G("Postcards are turned off. Turn them on in Setup.");
				case "not_configured":
					return G("No API key and secret are set up for this clinic or the default. Use Setup.");
				case "credentials_refused":
					return G("The postcard service rejected the API key or secret. Check them in Setup.");
				case CODE_VENDOR_REFUSED:
					return G("The postcard service refused this.");
				case "link_unreachable":
					return G("The server could not reach the postcard service. Try again shortly.");
				case "postcards_busy":
					return G("The postcard service is busy. Nothing was processed. Try again shortly.");
				case "address_not_allowed":
					return G("The editor address the postcard service returned is not allowed.");
				case "agreement_missing":
					return G("Patient names and addresses can't be sent until Setup records that a signed business associate agreement with the vendor is on file.");
				case "no_recipients":
					return G("Select at least one patient with a complete US mailing address.");
				case CodeEstimateEnded:
					return G("This price is no longer valid. Nothing was ordered. Get a new estimate.");
				case CodeMailingChanged:
					return G("A name or an address of this mailing was changed meanwhile. Nothing was ordered. Get a new estimate.");
				case "clinic_not_allowed":
					return G("Patients of a clinic that you may not use can't be mailed. Leave them out.");
				case "too_late":
					return G("This order can no longer be canceled.");
				case "send_again_not_offered":
					return G("Open PMS can't send this order again by itself. Look for it in the vendor's portal. If it isn't there, choose that, and order the mailing anew.");
				default:
					return null;
			}
		}
		#endregion Words
	}
}
