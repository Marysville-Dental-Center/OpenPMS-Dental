// READS-DEPOSITS, part 2 (docs/port-notes/READS-DEPOSITS.md, section 6): one ERA read through the OpenPMS API (getEraEdit), which reads the payer's message and says what is entered. The window is
// there at once and follows the events: a claim that a colleague enters is marked by itself. With the area off, the database is read. The window is filled by the same code either way.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.ClaimsArea;
using Claim=OpenPmsDentalBusiness.Claim;
using Etrans835Attach=OpenPmsDentalBusiness.Etrans835Attach;

namespace OpenPmsDental {
	public partial class FormEtrans835Edit {
		///<summary>Null: read from the database.</summary>
		private ApiScreen<EraQuestion,EraRead>? _apiScreenEra;
		private ReadsNotice? _readsNotice;
		private EraRead? _eraRead;
		///<summary>The ERA is in the window and nothing covers it any more. Not the same as _x835, which the first drawing sets: ApiScreen draws first and tells its state afterwards.</summary>
		private bool _isReadsShown;
		private bool _isPrintPreviewShown;

		private bool IsReadThroughApi => _apiScreenEra!=null;

		#region Opening
		///<summary>False: not read this way. Else the window is filled when the ERA is there.</summary>
		private bool Reads_Open() {
			if(!EraL.IsReadThroughApi) {
				return false;
			}
			_listHx835_ShortClaimProcs=new List<Hx835_ShortClaimProc>();//what became of a claim is the API's word (EraClaimState)
			_listEtrans835Attaches=new List<Etrans835Attach>();
			_readsNotice=new ReadsNotice(this,PanelClient,LayoutManager,Lan.g(this,"The ERA cannot be shown now."));
			_readsNotice.Hold();
			_apiScreenEra=new ApiScreen<EraQuestion,EraRead>(new ApiScreenSurroundings { ActionInvoke=_readsNotice.Invoke },"ERA",(question,jsonObject) => new EraRead(question,jsonObject),Reads_Draw,
				Reads_StateChanged);
			FormClosed+=(sender,e) => {
				_apiScreenEra.Dispose();
				_readsNotice.Dispose();
			};
			_apiScreenEra.Ask(new EraQuestion(EtransCur.EtransNum,TranSetId835??""));
			return true;
		}

		private void Reads_StateChanged(ScreenLoadState screenLoadState,Exception? exception) {
			if(IsDisposed || _isReadsShown) {
				return;//what is shown stays, and it is asked for again by itself
			}
			if(screenLoadState==ScreenLoadState.Failed && exception is ApiException apiException && apiException.Status==404) {
				_readsNotice!.Invoke(Reads_SayGone);
				return;
			}
			_readsNotice!.Tell(screenLoadState,exception);
			_isReadsShown=screenLoadState==ScreenLoadState.Shown && _x835!=null;//else somebody chooses one of several payments, which is asked for then
		}

		private void Reads_SayGone() {
			if(IsDisposed || _isEraDeleted) {
				return;
			}
			_isEraDeleted=true;//first: the window may be closed while the message is open
			MsgBox.Show(this,"ERA could not be found, it was most likely deleted.");
			Close();
		}

		///<summary>The message has several payments and the record does not say which it is.</summary>
		private void Reads_Choose() {
			if(IsDisposed || _x835!=null || _apiScreenEra!.Shown==null) {
				return;
			}
			EraRead eraRead=_apiScreenEra.Shown;
			if(eraRead.ChoicesWords!="") {
				MessageBox.Show(this,eraRead.ChoicesWords);
			}
			using FormEtrans835PickEob formEtrans835PickEob=new FormEtrans835PickEob(eraRead.ListChoices.Select(x => x.TransactionSet).ToList(),"",EtransCur,doOpenEtrans835:false);
			formEtrans835PickEob.ShowDialog();
			if(string.IsNullOrEmpty(formEtrans835PickEob.TransSetIdSelected)) {
				Close();
				return;
			}
			TranSetId835=formEtrans835PickEob.TransSetIdSelected;
			_apiScreenEra.Ask(new EraQuestion(EtransCur.EtransNum,TranSetId835));
		}
		#endregion Opening

		#region What came
		private void Reads_Draw(EraRead eraRead) {
			if(IsDisposed || _isEraDeleted) {
				return;
			}
			if(eraRead.X835==null) {
				_readsNotice!.Invoke(Reads_Choose);
				return;
			}
			bool isFirst=_x835==null;
			if(isFirst || !_x835!.TryTakeOver(eraRead.X835)) {
				_x835=eraRead.X835;
			}
			_eraRead=eraRead;
			if(isFirst) {
				EtransCur=eraRead.Etrans.Copy();
				_readsNotice!.Release();
				try {
					FillWindow();
				}
				catch {//half of it is not worked with, nor saved when the window closes; the next answer begins anew
					_x835=null;
					_readsNotice.Hold();
					throw;
				}
				Reads_AskClaimsNow(eraRead);
				_readsNotice.Invoke(() => {//after the drawing, as it asks for the ERA for paper and waits
					if(!IsDisposed && !_isEraDeleted) {
						FormEtrans835Edit_Shown(this,EventArgs.Empty);//the preview of one claim, which waited for the ERA
					}
				});
				return;
			}
			if(!_eraNoteBegun.IsChanged(textNote.Text)) {//else somebody types here: that stays, with what it was begun from, and is saved
				textNote.Text=eraRead.Etrans.Note;
				_eraNoteBegun.Take(eraRead.Etrans.Note);
			}
			EtransCur=eraRead.Etrans.Copy();
			Reads_ShowClaims();
			Reads_AskClaimsNow(eraRead);
		}

		///<summary>What the rows say that are on the claims now. Nobody waits for it: it is shown when it is there, unless the ERA was read again meanwhile. Without an answer nothing is said.</summary>
		private void Reads_AskClaimsNow(EraRead eraRead) {
			if(eraRead.HasTypedPayments) {//the API's own words, which came with the ERA
				bool isShownAnewOfApi=_eraClaimsNow.DictionaryNotes.Count>0;
				_eraClaimsNow=EraTypedBefore.OfApi(_x835!,eraRead.BatchRefusal==TypedPayments.RefusalAllOnPayments);
				ShowNothingToFinalize();
				ShowFinished();
				if(isShownAnewOfApi || _eraClaimsNow.DictionaryNotes.Count>0) {
					Reads_ShowClaims();
				}
				return;
			}
			System.Threading.Tasks.Task.Run(() => {
				EraClaimsNow eraClaimsNow=new EraClaimsNow();
				try {
					eraClaimsNow=EraTypedBefore.Read(eraRead.X835!,x => x.StateOfApi!.IsEntered);
				}
				catch(ApiException ex) {
					ApiLog.Write("ERA: the rows of its claims could not be read: "+ex.ToLogLine());
				}
				try {
					_readsNotice!.Invoke(() => {
						if(IsDisposed || _isEraDeleted || _eraRead!=eraRead) {
							return;
						}
						bool isShownAnew=eraClaimsNow.DictionaryNotes.Count+_eraClaimsNow.DictionaryNotes.Count>0;
						_eraClaimsNow=eraClaimsNow;
						ShowNothingToFinalize();
						if(isShownAnew) {
							Reads_ShowClaims();
						}
					});
				}
				catch(InvalidOperationException) when(IsDisposed || !IsHandleCreated) {
					return;//closed meanwhile
				}
			});
		}

		private List<string> GetKeysClaims() {
			return gridClaimDetails.ListGridRows.Select(x => ((Hx835_Claim)x.Tag).ClpSegmentIndex.ToString(CultureInfo.InvariantCulture)).ToList();
		}

		private void Reads_ShowClaims() {
			GridPlace gridPlace=new GridPlace(gridClaimDetails,GetKeysClaims());
			FillClaimDetails();
			gridPlace.Restore(gridClaimDetails,GetKeysClaims());
		}

		///<summary>After something was changed here. What is shown stays until the answer is there.</summary>
		private void Reads_AskAnew() {
			if(!IsDisposed && _apiScreenEra!.Question!=null) {
				_apiScreenEra.Ask(_apiScreenEra.Question,isAnew:true);
			}
		}

		///<summary>The ERA as it is now, shown too. False: it could not be read, which was said.</summary>
		private bool Reads_WaitForNow() {
			EraRead? eraRead=EraL.Wait(Lan.g(this,"Reading the ERA..."),() => EraReads.Read(_eraRead!.Question)??throw EraReads.MakeGone());
			if(eraRead?.X835==null) {
				return false;
			}
			Reads_Draw(eraRead);
			return true;
		}
		#endregion What came

		#region Work with a claim
		///<summary>Of a claim that is not matched, or whose match was undone: a claim that somebody picks. Null: none.</summary>
		private Claim? GetClaimMatched(Hx835_Claim hx835_Claim) {
			if(!IsReadThroughApi) {
				return hx835_Claim.GetClaimFromDb();
			}
			Claim? claim=hx835_Claim.StateOfApi?.Claim;
			return claim?.ClaimNum==hx835_Claim.ClaimNum ? claim : null;//else detached or matched with another claim a moment ago, and the ERA is not read again yet
		}

		///<summary>Find Claim Match: the claims that the API finds for these, which are detached, in their order; 0 for none. Null: it could not be asked, which was said.</summary>
		private List<long>? Reads_FindMatches(List<Hx835_Claim> listHx835_Claims) {
			EraQuestion eraQuestion=new EraQuestion(_eraRead!.Question.EtransNum,_eraRead.Question.TransactionSet,listFindFor:listHx835_Claims.Select(x => x.ClpSegmentIndex));
			EraRead? eraRead=EraL.Wait(Lan.g(this,"Looking for the claims..."),() => EraReads.Read(eraQuestion)??throw EraReads.MakeGone());
			if(eraRead?.X835==null) {
				return null;
			}
			return listHx835_Claims.ConvertAll(x => eraRead.X835.ListClaimsPaid.Find(y => y.ClpSegmentIndex==x.ClpSegmentIndex)?.ClaimNum??0);
		}

		///<summary>Aging of the families of the claims' patients.</summary>
		private List<long> Reads_GetPatNums() {
			return _x835!.ListClaimsPaid.Where(x => x.StateOfApi?.Claim!=null).Select(x => x.StateOfApi!.Claim!.PatNum).Distinct().ToList();
		}
		#endregion Work with a claim
	}
}
