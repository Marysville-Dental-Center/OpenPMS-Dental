// LEGACY-SEND, slice LS-5 (docs/specs/legacy-claims-sending.md, section 13, bug 45): what the attachment windows change on a claim: the paperwork flags, the attachment ID, the narrative and the list of
// files. Only what the window changed is saved, on the claim as it is by then: the window holds a claim that others may have changed since. While the OpenPMS API keeps the claims, by it (saveClaimEdit).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json.Nodes;
using CodeBase;
using OpenPmsDentalBusiness.Api;

namespace OpenPmsDentalBusiness {
	///<summary>Made before the window changes its claim; Save compares with that.</summary>
	public sealed class ClaimAttachmentSave {
		public const string TextNotSaved="The attachments could not be saved on the claim:";
		public const string TextVendorHasThem="The clearinghouse has them under this attachment ID:";
		public const string TextNothingSent="Nothing was sent to the clearinghouse.";
		public const string TextClaimGone="The claim has been deleted by another user.";
		private const int TRIES_MAX=3;
		///<summary>Tests only: the claim as it is stored, without a database.</summary>
		public static System.Func<long,Claim?>? FuncReadClaimForTests { get; set; }
		private readonly Claim _claim;
		private string _attachedFlags="";
		private string _attachmentID="";
		private string _narrative="";
		private List<ClaimAttach> _listClaimAttaches=new List<ClaimAttach>();
		///<summary>The last save went through the OpenPMS API, which writes the lines of the Audit Trail.</summary>
		private bool _isSavedByApi;

		public ClaimAttachmentSave(Claim claim) {
			_claim=claim;
			Remember();
		}

		private void Remember() {
			_attachedFlags=_claim.AttachedFlags??"";
			_attachmentID=_claim.AttachmentID??"";
			_narrative=_claim.Narrative??"";
			_listClaimAttaches=(_claim.Attachments??new List<ClaimAttach>()).ToList();
		}

		///<summary>The window's claim as it was when this was made, or last saved.</summary>
		public void Revert() {
			_claim.AttachedFlags=_attachedFlags;
			_claim.AttachmentID=_attachmentID;
			_claim.Narrative=_narrative;
			_claim.Attachments=_listClaimAttaches.ToList();
		}

		///<summary>Saves what the window changed. Throws ODException, for staff, when the claim is gone or the OpenPMS API refuses or does not answer: with the attachment ID, which the clearinghouse
		///knows them by and which nothing else on this computer keeps. isAtClearinghouse false: the attachments go only after this save (EDS), so when it fails nothing was sent.</summary>
		public void Save(bool isAtClearinghouse=true) {
			try {
				_isSavedByApi=ApiClaims.IsClaimsAreaServed();
				if(!_isSavedByApi) {
					Claim claimOld=ReadStored(isAtClearinghouse,out Claim claimToSave);
					Claims.Update(claimToSave,claimOld);
					ClaimAttaches.SaveChanges(claimOld,claimToSave);
					Remember();
					return;
				}
				for(int i=1;;i++) {
					string? eTag=ApiClaims.GetClaimETag(_claim.ClaimNum);//before the claim is read, so that no change in between is missed
					Claim claimStored=ReadStored(isAtClearinghouse,out Claim claimNew);
					JsonObject? jsonObjectSave=MakeSaveJson(claimStored,claimNew);
					if(jsonObjectSave==null) {
						break;
					}
					try {
						if(ApiClaims.SaveClaimEditAnswered(_claim.ClaimNum,jsonObjectSave,x => null,eTagRead:eTag)==null) {
							throw new ODException(MakeText(Lans.g("ClaimAttachmentSave","The OpenPMS API asked a question that this window cannot answer."),isAtClearinghouse));
						}
						break;
					}
					catch(ApiPreconditionFailedException) when(i<TRIES_MAX) {//somebody saved the claim at this very moment: on that one, then
					}
				}
			}
			catch(ApiException ex) {
				ApiLog.Write("LEGACY-SEND: the attachments of claim "+_claim.ClaimNum.ToString(CultureInfo.InvariantCulture)+" were not saved: "+ex.ToLogLine());
				throw new ODException(MakeText(ClaimsAreaRouted.GetPlainText(ex),isAtClearinghouse),ex);
			}
			Remember();
		}

		///<summary>After the save that took the clearinghouse's attachment ID off the claim: the line of the Audit Trail, unless the OpenPMS API wrote it with that save.</summary>
		public void LogRemoved(string attachmentIDRemoved,System.DateTime dateTimeClaimPrevious) {
			if(_isSavedByApi) {
				return;
			}
			Api.SecurityArea.AuditTrailLines.EnterOwn(() => SecurityLogs.MakeLogEntry(EnumPermType.ClaimEdit,_claim.PatNum
				,$"Removed attachment {attachmentIDRemoved} from {RecordReferenceText.Of(RecordKind.Claim,_claim.ClaimNum)}",_claim.ClaimNum,dateTimeClaimPrevious));
		}

		///<summary>The claim as it is stored now. claimNew: the same with what the window changed.</summary>
		private Claim ReadStored(bool isAtClearinghouse,out Claim claimNew) {
			Claim claimStored=(FuncReadClaimForTests!=null ? FuncReadClaimForTests(_claim.ClaimNum) : Claims.GetClaim(_claim.ClaimNum))
				??throw new ODException(MakeText(Lans.g("ClaimAttachmentSave",TextClaimGone),isAtClearinghouse));
			claimNew=claimStored.Copy();
			claimNew.Attachments=(claimStored.Attachments??new List<ClaimAttach>()).ToList();
			Apply(claimNew);
			return claimStored;
		}

		private string MakeText(string reason,bool isAtClearinghouse) {
			string text=Lans.g("ClaimAttachmentSave",TextNotSaved)+"\r\n"+reason;
			if(!isAtClearinghouse) {
				return text+"\r\n\r\n"+Lans.g("ClaimAttachmentSave",TextNothingSent);
			}
			return text+(string.IsNullOrWhiteSpace(_claim.AttachmentID) ? "" : "\r\n\r\n"+Lans.g("ClaimAttachmentSave",TextVendorHasThem)+" "+_claim.AttachmentID);
		}

		///<summary>Puts what the window changed on the claim as it is now. What others changed stays, also another flag or file.</summary>
		public void Apply(Claim claimNow) {
			string attachedFlags=_claim.AttachedFlags??"";
			if(attachedFlags!=_attachedFlags) {
				if((claimNow.AttachedFlags??"")==_attachedFlags) {
					claimNow.AttachedFlags=attachedFlags;
				}
				else {
					List<string> listBefore=ClaimAttaches.ParseAttachedFlags(_attachedFlags);
					List<string> listAfter=ClaimAttaches.ParseAttachedFlags(attachedFlags);
					claimNow.AttachedFlags=ClaimAttaches.JoinAttachedFlags(ClaimAttaches.ParseAttachedFlags(claimNow.AttachedFlags).Except(listBefore.Except(listAfter)).Union(listAfter.Except(listBefore)).ToList());
				}
			}
			if((_claim.AttachmentID??"")!=_attachmentID) {
				claimNow.AttachmentID=_claim.AttachmentID??"";
			}
			if((_claim.Narrative??"")!=_narrative) {
				claimNow.Narrative=_claim.Narrative??"";
			}
			List<ClaimAttach> listAfterwards=_claim.Attachments??new List<ClaimAttach>();
			foreach(ClaimAttach claimAttach in _listClaimAttaches.Where(x => !listAfterwards.Contains(x))) {
				int index=claimNow.Attachments.FindIndex(x => IsSame(x,claimAttach));//its number is another one after each save
				if(index>=0) {
					claimNow.Attachments.RemoveAt(index);
				}
			}
			claimNow.Attachments.AddRange(listAfterwards.Where(x => !_listClaimAttaches.Contains(x)));
		}

		private static bool IsSame(ClaimAttach claimAttach,ClaimAttach claimAttachOther) {
			return claimAttach.ActualFileName==claimAttachOther.ActualFileName && claimAttach.DisplayedFileName==claimAttachOther.DisplayedFileName
				&& claimAttach.ImageReferenceId==claimAttachOther.ImageReferenceId;
		}

		///<summary>saveClaimEdit's body: nothing of the claim but what changed. Null when nothing did.</summary>
		private static JsonObject? MakeSaveJson(Claim claimStored,Claim claimNew) {
			JsonObject jsonObjectClaim=new JsonObject();
			void Add(string name,string? before,string? after) {
				if((before??"")!=(after??"")) {
					jsonObjectClaim[name]=after??"";
				}
			}
			Add("AttachedFlags",claimStored.AttachedFlags,claimNew.AttachedFlags);
			Add("AttachmentID",claimStored.AttachmentID,claimNew.AttachmentID);
			Add("Narrative",claimStored.Narrative,claimNew.Narrative);
			bool isListChanged=!(claimStored.Attachments??new List<ClaimAttach>()).SequenceEqual(claimNew.Attachments);
			if(jsonObjectClaim.Count==0 && !isListChanged) {
				return null;
			}
			JsonObject jsonObject=new JsonObject { ["Claim"]=jsonObjectClaim };
			if(isListChanged) {
				jsonObject["Attachments"]=ClaimsEditRouted.MakeAttachmentsJson(claimNew,null);
			}
			return jsonObject;
		}
	}
}
