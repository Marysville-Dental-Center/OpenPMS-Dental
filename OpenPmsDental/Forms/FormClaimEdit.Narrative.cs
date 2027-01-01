// SCRIBE-7 (docs/specs/scribe-orders-documents-visits.md, section 2; docs/specs/ui-organization.md #81): Write Narrative... under the claim's note: the claim
// narrative drafted from the chart in its own window, put into the note on the screen within what the claim's format takes (ClaimNoteRoom), or attached to
// the claim as Attach Files attaches a text file. Edit Claim's own Save saves either. Off where the claim cannot be saved (sent without the permission,
// locked by someone else, a hidden clinic). While a narrative that went nowhere is open, the claim is not saved, sent or closed under it.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Speech;
using OpenPmsDentalBusiness.Eclaims;
using Claim=OpenPmsDentalBusiness.Claim;
using ClaimAttach=OpenPmsDentalBusiness.ClaimAttach;
using ClaimAttachStore=OpenPmsDentalBusiness.Api.ClaimsArea.ClaimAttachStore;

namespace OpenPmsDental {
	public partial class FormClaimEdit {
		public const string TextNarrativeOpen="This claim's narrative is not in the claim yet. Put it in the claim's note or attach it, or close this window.";
		private const string _textNotNow="The claim cannot be changed now, so the narrative was not put into it.";
		private UI.Button? _butNarrative;
		///<summary>The main window's; the tests give their own.</summary>
		public Func<DocumentWindows?> FuncDocumentWindows=DocumentWindows.Find;

		///<summary>In Load, before the claim's lock, which turns every control off when someone else has the claim.</summary>
		private void Narrative_Init() {
			DocumentWindows? documentWindows=FuncDocumentWindows();
			if(documentWindows==null || !documentWindows.IsShown || _claim.ClaimNum==0) {
				return;
			}
			_butNarrative=new UI.Button { Name="butNarrative",Text=Lan.g(this,"Write Narrative..."),
				Bounds=new Rectangle(textNote.Left,textNote.Bottom+LayoutManager.Scale(6),LayoutManager.Scale(112),LayoutManager.Scale(24)),
				Enabled=!_isNotAuthorized && !_isClinicHidden };
			_butNarrative.Click+=butNarrative_Click;
			LayoutManager.Add(_butNarrative,textNote.Parent);
			FormClosed+=(sender,e) => documentWindows.FindNarrative(_claim.ClaimNum)?.CloseNow();
		}

		private void butNarrative_Click(object? sender,EventArgs e) {
			DocumentWindows? documentWindows=FuncDocumentWindows();
			if(documentWindows==null) {
				return;
			}
			documentWindows.WriteNarrative(new DocumentNarrative(_claim,Narrative_GetRoom(),this) {
				PatientName=_patient.GetNameFL(),CarrierName=Carriers.GetName(InsPlans.GetPlan(_claim.PlanNum,_listInsPlans)?.CarrierNum??0),
				FuncGetNote=() => textNote.Text,FuncSetNote=Narrative_SetNote,
				FuncAttach=Narrative_IsAttachmentHere() ? Narrative_Attach : (Func<string,DocumentUseResult>?)null,
			});
		}

		///<summary>By where the claim goes as it stands: its clearinghouse's format, or its claim form when it is printed.</summary>
		private ClaimNoteRoom Narrative_GetRoom() {
			ClaimSendQueueItem? claimSendQueueItem=Claims.GetQueueList(_claim.ClaimNum,_claim.ClinicNum,0)?.FirstOrDefault();
			bool isPrinted=claimSendQueueItem==null || !claimSendQueueItem.CanSendElect || _clearinghouse==null || _clearinghouse.Eformat==ElectronicClaimFormat.None;
			long claimFormNum=_claim.ClaimForm>0 ? _claim.ClaimForm : InsPlans.GetPlan(_claim.PlanNum,_listInsPlans)?.ClaimFormNum??0;
			return ClaimNoteRoom.For(_claim,isPrinted ? null : _clearinghouse,_claim.MedType,isPrinted ? ClaimForms.GetClaimForm(claimFormNum) : null);
		}

		private bool Narrative_CanChange() {
			return !IsDisposed && !_isLockReadOnly && _butNarrative!=null && _butNarrative.Enabled && !textNote.ReadOnly;
		}

		///<summary>Into the note on the screen; the claim's Save keeps it.</summary>
		private string Narrative_SetNote(string note) {
			if(!Narrative_CanChange()) {
				return Lan.g(this,_textNotNow);
			}
			textNote.Text=note;
			tabControlMain.SelectedTab=tabGeneral;
			return "";
		}

		///<summary>False when this claim's attachments are made in another window (DentalXChange's and EDS's), which has a narrative of its own.</summary>
		private bool Narrative_IsAttachmentHere() {
			return _clearinghouse==null || !_clearinghouse.IsAttachmentSendAllowed || (_clearinghouse.CommBridge!=EclaimsCommBridge.ClaimConnect
				&& _clearinghouse.CommBridge!=EclaimsCommBridge.EDS);
		}

		///<summary>As Attach Files attaches a text file: a PDF made from it, or its pages as pictures where the OpenPMS API prints pictures only.</summary>
		private DocumentUseResult Narrative_Attach(string text) {
			if(!Narrative_CanChange()) {
				return DocumentUseResult.NotUsed(Lan.g(this,_textNotNow));
			}
			if(PrefC.AtoZfolderUsed==DataStorageType.InDatabase) {
				return DocumentUseResult.NotUsed(Lan.g(this,"Files cannot be attached while images are kept in the database."));
			}
			int countBefore=_claim.Attachments.Count;
			bool isAttached=true;
			try {
				byte[] arrayPdf=ClaimAttachFiles.MakePdfFromText(Encoding.UTF8.GetBytes(text));
				const string nameShown="Narrative.pdf";
				if(OpenPmsApiClaimAttachments.IsApiConnection(_clearinghouse) && !OpenPmsApiClaimAttachments.IsAttachmentPagesServed()) {
					List<byte[]> listPages=ClaimAttachPages.GetPagePictures(nameShown,arrayPdf,"the narrative of claim "+_claim.ClaimNum.ToString(CultureInfo.InvariantCulture));
					for(int i=0;i<listPages.Count;i++) {
						isAttached=isAttached && Narrative_AddAttachment(listPages[i],".png",ClaimAttachPages.GetPageDisplayName(nameShown,i,listPages.Count));
					}
				}
				else {
					isAttached=Narrative_AddAttachment(arrayPdf,".pdf",nameShown);
				}
			}
			catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException || ex is InvalidOperationException || ex is ArgumentException
				|| ex is ApplicationException)//no images folder, or one that cannot be reached
			{
				ApiLog.Write("Claim "+_claim.ClaimNum.ToString(CultureInfo.InvariantCulture)+": its narrative could not be attached: "+ex.GetType().Name);
				return DocumentUseResult.NotUsed(Lan.g(this,"The narrative could not be attached. Check that the images folder can be reached, and try again."));
			}
			if(!isAttached) {//the upload was cancelled: not a part of it either
				_claim.Attachments.RemoveRange(countBefore,_claim.Attachments.Count-countBefore);
				return DocumentUseResult.NotUsed();
			}
			checkAttachNarrative.Checked=true;
			FillAttachments();
			tabControlMain.SelectedTab=tabAttachments;
			return DocumentUseResult.Used("",isClosing:true);
		}

		///<summary>Writes the file where every claim attachment is kept and adds it to the claim's list. False when the user cancelled an upload.</summary>
		private bool Narrative_AddAttachment(byte[] arrayBytes,string extension,string displayedFileName) {
			if(ClaimAttachStore.IsOn) {//READS-RD6
				return Reads_AddAttachment(arrayBytes,extension,displayedFileName);
			}
			string fileName=DateTime.Now.ToString("yyyyMMdd",CultureInfo.InvariantCulture)+"_"+Guid.NewGuid().ToString("N")+extension;
			if(!EmailAttachL.TryGetAttachPath(out string attachPath)) {
				return false;
			}
			if(CloudStorage.IsCloudStorage) {
				UI.ProgressWin progressWin=new UI.ProgressWin { StartingMessage="Uploading..." };//as Attach Files
				progressWin.ActionMain=() => CloudStorage.Upload(attachPath,fileName,arrayBytes);
				progressWin.ShowDialog();
				if(progressWin.IsCancelled) {
					return false;
				}
			}
			else {
				File.WriteAllBytes(ODFileUtils.CombinePaths(attachPath,fileName),arrayBytes);
			}
			_claim.Attachments.Add(new ClaimAttach { DisplayedFileName=displayedFileName,ActualFileName=fileName });
			_typedEditWatch?.MarkChanged();
			return true;
		}

		///<summary>Before the claim is saved, sent or closed: false while its narrative is open with a text that went nowhere, which is then in front and says
		///so. One with no text is closed.</summary>
		private bool Narrative_CanClose() {
			FrmDocumentDraft? frmDocumentDraft=FuncDocumentWindows()?.FindNarrative(_claim.ClaimNum);
			if(frmDocumentDraft==null) {
				return true;
			}
			if(!frmDocumentDraft.HasUnusedText) {
				frmDocumentDraft.CloseNow();
				return true;
			}
			frmDocumentDraft.BringForward();
			frmDocumentDraft.Notice(TextNarrativeOpen);
			return false;
		}
	}
}
