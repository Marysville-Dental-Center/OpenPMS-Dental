// READS-RD6 (docs/port-notes/READS-RD6.md, section 20): Edit Transaction read through the OpenPMS API: the transaction, its acknowledgement, both messages and what names the claim in one answer. A note
// is saved only when it was changed, with the version it was read with. Off in this build, where the database is read.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Windows.Forms;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.ClaimsArea;
using Etrans=OpenPmsDentalBusiness.Etrans;

namespace OpenPmsDental {
	public partial class FormEtransEdit {
		///<summary>A note as it is stored now, by the last answer.</summary>
		private sealed class NoteStored {
			public string Note="";
			public string ETag="";
		}

		///<summary>Null: read from the database.</summary>
		private NoteStored? _noteStored;
		private NoteStored? _noteStoredAck;

		private void Reads_Open() {
			long etransNum=EtransCur.EtransNum;
			ApiWindowRead.Open(this,LayoutManager,() => EtransEditReads.Read(etransNum)??throw EtransEditReads.MakeGone(),Reads_Fill,apiException => {
				TaskSideWindows.TellNoAnswer(this,apiException,EtransEditReads.TextGone);
				DialogResult=DialogResult.Cancel;
			});
		}

		private void Reads_Fill(EtransEditRead etransEditRead) {
			EtransCur=etransEditRead.Etrans.Row;
			_msgText=etransEditRead.Etrans.MessageText;
			_noteStored=new NoteStored { Note=EtransCur.Note??"",ETag=etransEditRead.Etrans.ETag };
			_etransAck=etransEditRead.Ack?.Row!;
			if(etransEditRead.Ack!=null) {
				_msgTextAck=etransEditRead.Ack.MessageText;
				_noteStoredAck=new NoteStored { Note=_etransAck.Note??"",ETag=etransEditRead.Ack.ETag };
			}
			EtransEditClaim? claim=etransEditRead.Claim;
			FillWindow(EtransCur.ClaimNum==0 ? "" : claim!=null ? RecordNameReader.GetClaimWhat(claim.ClaimNum,claim.DateService?.ToDateTime(System.TimeOnly.MinValue)??System.DateTime.MinValue,claim.CarrierName)
				: etransEditRead.IsClaimGone ? RecordNameReader.GetClaimWhatGone(EtransCur.ClaimNum) : EtransCur.ClaimNum.ToString());
			if(etransEditRead.HasErasNotListed) {
				ShowErasNotListed();
			}
		}

		///<summary>Nothing when it was not changed. Throws ApiException, also when somebody else saved it meanwhile.</summary>
		private static void Reads_SaveNote(Etrans etrans,NoteStored noteStored) {
			string note=etrans.Note??"";
			if(note==noteStored.Note) {
				return;
			}
			noteStored.ETag=ApiClaims.UpdateEtransNote(etrans.EtransNum,note,isEraWindowClosed:false,noteStored.ETag);
			noteStored.Note=note;
		}
	}
}
