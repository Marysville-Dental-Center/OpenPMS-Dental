// The window Before and After without its window (docs/specs/share-images.md, section 5): what it shows, what each click changes, and what is sent. Tested without a window and without a server.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CodeBase;
using OpenPmsDentalBusiness;
using Task=System.Threading.Tasks.Task;

namespace OpenPmsDental.ImageShares {
	///<summary>Used on the window's thread alone. What a method waits for comes back to that thread; an answer that is no longer wanted changes nothing.</summary>
	public sealed class BeforeAfterModel {
		///<summary>So many places in both pictures are enough to line them up; more make it truer.</summary>
		public const int PlacesMin=2;
		public const int PlacesMax=4;
		///<summary>So little at a corner is drawn in the color of the picture's edge: nobody sees it.</summary>
		private const double UnfilledUnseen=0.02;
		///<summary>Undo goes back so many steps.</summary>
		private const int UndoMax=50;
		private readonly IImageSharing _imageSharing;
		private readonly List<View> _listViews;
		private readonly List<SharedImage> _listShares;
		private readonly List<(double x,double y)> _listMarksBefore=new List<(double x,double y)>();
		private readonly List<(double x,double y)> _listMarksAfter=new List<(double x,double y)>();
		private int _idxShown;
		///<summary>What the last change was: more of the same, such as a drag or a button held, is one step for Undo.</summary>
		private string _kindLast="";
		///<summary>The last press that was not answered: pressed again with the same content it is the same press for the server, so nothing is done twice.</summary>
		private (List<ShareItem> listItems,bool isNotify,Guid key)? _unanswered;

		///<summary>One before and after as it is now, and how often it was changed here.</summary>
		private sealed class View {
			public Comparison Comparison=null!;
			public int Revision;
			public bool IsChanged;
			public readonly List<(Comparison comparison,bool isChanged)> ListUndo=new List<(Comparison,bool)>();
		}

		public SharePatient Patient { get; }
		public IReadOnlyList<PortalReader> Readers { get; }
		public ShareRights Rights { get; }
		///<summary>Something else is to be drawn.</summary>
		public event EventHandler? Changed;

		public BeforeAfterModel(BeforeAfterData beforeAfterData,ShareRights shareRights,IImageSharing imageSharing,int idxShown=0) {
			if(beforeAfterData.Comparisons.Count==0) {
				throw new ArgumentException("No before and after to show.",nameof(beforeAfterData));
			}
			Patient=beforeAfterData.Patient;
			Readers=beforeAfterData.Readers;
			Rights=shareRights;
			_imageSharing=imageSharing;
			_listViews=beforeAfterData.Comparisons.Select(x => new View { Comparison=x }).ToList();
			_listShares=beforeAfterData.Shares.ToList();
			_idxShown=Math.Clamp(idxShown,0,_listViews.Count-1);
		}

		#region What it shows
		public IReadOnlyList<Comparison> Comparisons => _listViews.Select(x => x.Comparison).ToList();
		public int IdxShown => _idxShown;
		public Comparison Shown => _listViews[_idxShown].Comparison;
		///<summary>What Move, Zoom, Turn and Flip change.</summary>
		public MovingPart Moving { get; private set; }=MovingPart.After;
		///<summary>Places are being marked in both pictures.</summary>
		public bool IsMarking { get; private set; }
		///<summary>The server works: nothing can be pressed.</summary>
		public bool IsBusy { get; private set; }
		///<summary>Every view was put away or deleted: the window closes.</summary>
		public bool IsEmpty { get; private set; }
		public bool IsChanged => _listViews.Any(x => x.IsChanged);

		///<summary>The sharing that the patient sees now, or null.</summary>
		public SharedImage? GetShared(Comparison comparison) {
			return comparison.ComparisonNum==0 ? null : _listShares.Where(x => x.ComparisonNum==comparison.ComparisonNum && !x.IsEnded).OrderByDescending(x => x.ShareNum).FirstOrDefault();
		}

		///<summary>What the button shares: all views together that the patient does not see as they are here. Of one that nobody is sure of only itself, while it is the one that is looked at.</summary>
		private IEnumerable<View> GetViewsToShare() {
			bool isAlone=Shown.IsToLookAt;
			return _listViews.Where(x => (!isAlone || x==_listViews[_idxShown]) && (x.IsChanged || GetShared(x.Comparison)?.HasChanged!=false));
		}

		///<summary>Those that go out with the next press: the windows show every one, and wait for its pictures.</summary>
		public IReadOnlyList<Comparison> ComparisonsToShare => GetViewsToShare().Select(x => x.Comparison).ToList();

		///<summary>Those that keep the others from being shared with one press, until somebody has looked at them.</summary>
		private List<Comparison> GetToLookAtFirst() {
			return Shown.IsToLookAt ? new List<Comparison>() : ComparisonsToShare.Where(x => x.IsToLookAt).ToList();
		}

		///<summary>The patient sees every view as it is here.</summary>
		public bool IsShared => !GetViewsToShare().Any();

		public IReadOnlyList<(double x,double y)> GetMarks(BeforeAfterSide side) {
			return side==BeforeAfterSide.Before ? _listMarksBefore : _listMarksAfter;
		}

		///<summary>The one button: Share with a name, or Save for who may make a before and after but not share it.</summary>
		public string GetMainButton() {
			if(!Rights.CanShare && Rights.CanMake) {
				return Say("Save");
			}
			return ShareTexts.GetShareButton(Patient,Readers,GetViewsToShare().Count());
		}

		public bool IsMainButtonEnabled => !IsBusy && !IsMarking && (Rights.CanShare ? GetViewsToShare().Any() && GetToLookAtFirst().Count==0 : (Rights.CanMake && GetViewsToSave().Any()));

		///<summary>What is missing for the main button, or "".</summary>
		public string GetWhyNot() {
			if(!Rights.CanShare) {
				return Say("Sharing needs the permission")+" "+EnumPermType.ImageShare.GetDescription()+".";
			}
			List<Comparison> listToLookAt=GetToLookAtFirst();
			return listToLookAt.Count==0 ? "" : Say("Please look first at")+": "+string.Join(", ",listToLookAt.Select(x => ShareTexts.GetViewName(x,_listViews.FindIndex(y => y.Comparison==x))))+". "+Say("Share it, line it up, or put it away.");
		}

		///<summary>Below the pictures.</summary>
		public string GetStatus() {
			if(IsBusy) {
				return Say("One moment...");
			}
			if(IsMarking) {
				int place=Math.Min(_listMarksBefore.Count,_listMarksAfter.Count)+1;
				string number=place.ToString(CultureInfo.CurrentCulture)+" "+Say("of")+" "+(_listMarksAfter.Count<PlacesMin ? PlacesMin : PlacesMax).ToString(CultureInfo.CurrentCulture);
				return Say("Click the same place in both pictures, such as the corner of a tooth. Place")+" "+number+", "
					+(_listMarksBefore.Count==_listMarksAfter.Count ? Say("in either picture.") : (_listMarksBefore.Count<_listMarksAfter.Count ? Say("now in the left one.") : Say("now in the right one.")));
			}
			string text=ShareTexts.GetHowLinedUp(Shown);
			double unfilled=Math.Max(Shown.Before.Frame.GetUnfilled(Shown.AspectRatio,Shown.Before.SizePicture),Shown.After.Frame.GetUnfilled(Shown.AspectRatio,Shown.After.SizePicture));
			return unfilled<=UnfilledUnseen ? text : text+" "+Say("An edge stays black.");
		}

		///<summary>Ends every one of them that the patient sees, and says so.</summary>
		public string GetStopButton() {
			int count=_listViews.Count(x => GetShared(x.Comparison)!=null);
			return count<2 ? Say("Stop Sharing") : Say("Stop Sharing All")+" "+count.ToString(CultureInfo.CurrentCulture);
		}

		///<summary>Put away: what the server made and nobody kept. Delete: what a person made.</summary>
		public bool CanPutAway => Shown.ComparisonNum!=0 && GetShared(Shown)==null && !IsBusy && (Rights.CanMake || Rights.CanShare);
		public string GetPutAwayButton() {
			return Shown.State==ComparisonState.Made ? Say("Delete") : Say("Put Away");
		}
		#endregion

		#region Changing it
		public void Select(int idx) {
			if(idx<0 || idx>=_listViews.Count || idx==_idxShown) {
				return;
			}
			_idxShown=idx;
			IsMarking=false;
			ForgetMarks();
			EndStep();
			Changed?.Invoke(this,EventArgs.Empty);
		}

		public void SetMoving(MovingPart movingPart) {
			Moving=movingPart;
			EndStep();
			Changed?.Invoke(this,EventArgs.Empty);
		}

		///<summary>A change by a person. isPlaced: of how the two lie, which is theirs from then on.</summary>
		private void Change(Comparison comparison,bool isPlaced,string kind) {
			View view=_listViews[_idxShown];
			if(IsBusy || comparison.Equals(view.Comparison)) {
				return;
			}
			KeepForUndo(view,kind);
			view.Comparison=comparison.With(x => {
				if(isPlaced) {
					x.LinedUpBy=ComparisonLinedUpBy.Person;
					x.Doubt=ComparisonDoubt.None;
				}
				x.State=isPlaced || x.State!=ComparisonState.ToLookAt ? ComparisonState.Made : x.State;//other words make nobody sure that the two lie right
			});
			view.Revision++;
			view.IsChanged=true;
			Changed?.Invoke(this,EventArgs.Empty);
		}

		private void KeepForUndo(View view,string kind) {
			if(kind==_kindLast && view.ListUndo.Count>0) {
				return;
			}
			_kindLast=kind;
			view.ListUndo.Add((view.Comparison,view.IsChanged));
			if(view.ListUndo.Count>UndoMax) {
				view.ListUndo.RemoveAt(0);
			}
		}

		///<summary>The button was let go: what comes next is a step of its own, also when it is the same.</summary>
		public void EndStep() {
			_kindLast="";
		}

		public bool CanUndo => !IsBusy && !IsMarking && _listViews[_idxShown].ListUndo.Count>0;

		public void Undo() {
			if(!CanUndo) {
				return;
			}
			View view=_listViews[_idxShown];
			(Comparison comparison,bool isChanged)=view.ListUndo[view.ListUndo.Count-1];
			view.ListUndo.RemoveAt(view.ListUndo.Count-1);
			view.Comparison=comparison;
			view.IsChanged=isChanged;
			view.Revision++;
			EndStep();
			Changed?.Invoke(this,EventArgs.Empty);
		}

		private void ChangeFrame(Func<ComparisonFrame,Size,ComparisonFrame> funcChange,string kind,double? aspectRatio=null) {
			Comparison comparison=Shown;
			foreach(BeforeAfterSide side in new[] { BeforeAfterSide.Before,BeforeAfterSide.After }) {
				if(aspectRatio!=null || Moving==MovingPart.Both || (Moving==MovingPart.Before)==(side==BeforeAfterSide.Before)) {
					ComparisonSide comparisonSide=comparison.GetSide(side);
					comparison=comparison.WithFrame(side,funcChange(comparisonSide.Frame,comparisonSide.SizePicture));
				}
			}
			if(aspectRatio!=null) {
				comparison=comparison.With(x => x.AspectRatio=aspectRatio.Value);
			}
			Change(comparison,isPlaced:true,kind);
		}

		public void Move(double u,double v) {
			ChangeFrame((x,size) => x.Moved(u,v,size),"move");
		}

		public void Zoom(double factor) {
			ChangeFrame((x,size) => x.Zoomed(factor),"zoom");
		}

		public void Turn(double degrees) {
			ChangeFrame((x,size) => x.Turned(degrees),"turn");
		}

		public void Flip() {
			EndStep();
			ChangeFrame((x,size) => x.Flipped(),"flip");
			EndStep();
		}

		///<summary>Another frame for both pictures: its middle and how much wider it is, seen from the one before (FrameCutEventArgs).</summary>
		public void Reframe(double u,double v,double factor,double aspectRatio) {
			EndStep();
			ChangeFrame((x,size) => x.Reframed(u,v,factor,size),"frame",Math.Clamp(aspectRatio,0.2,5));
			EndStep();
		}

		///<summary>Another shape of the frame, within the one before: so no edge turns black by it.</summary>
		public void SetShape(double aspectRatio) {
			if(Math.Abs(aspectRatio-Shown.AspectRatio)>0.005) {
				Reframe(0,0,Math.Min(1,aspectRatio/Shown.AspectRatio),aspectRatio);
			}
		}

		///<summary>Back to what the server proposed; asked for anew when it isn't known here.</summary>
		public async Task ResetAsync(CancellationToken cancellationToken) {
			Comparison comparison=Shown;
			Comparison? proposed=comparison.Proposed??(comparison.State==ComparisonState.Made ? null : comparison);
			if(proposed==null) {
				(Comparison comparison,bool isChanged) first=_listViews[_idxShown].ListUndo.FirstOrDefault();
				proposed=first.comparison?.State!=ComparisonState.Made ? first.comparison : null;
			}
			if(proposed==null || proposed.Before.DocNum!=comparison.Before.DocNum) {
				await LineUpAsync(Array.Empty<MarkedPlace>(),cancellationToken);
				return;
			}
			EndStep();
			Change(comparison.WithFrame(BeforeAfterSide.Before,proposed.Before.Frame).WithFrame(BeforeAfterSide.After,proposed.After.Frame).With(x => {
				x.AspectRatio=proposed.AspectRatio;
				x.LinedUpBy=ComparisonLinedUpBy.Server;
				x.IsSure=proposed.IsSure;
				x.Doubt=proposed.Doubt;
				x.Fit=proposed.Fit;
			}),isPlaced:false,"reset");
			EndStep();
		}

		///<summary>The other picture is the before. The labels stay where they are: the left one is called Before.</summary>
		public void Swap() {
			ComparisonSide comparisonSideBefore=Shown.After.With(x => x.Label=Shown.Before.Label);
			ComparisonSide comparisonSideAfter=Shown.Before.With(x => x.Label=Shown.After.Label);
			EndStep();
			Change(Shown.With(x => {
				x.Before=comparisonSideBefore;
				x.After=comparisonSideAfter;
			}),isPlaced:false,"swap");
			EndStep();
		}

		public void SetTitle(string title) {
			Change(Shown.With(x => x.Title=title.Trim()),isPlaced:false,"title");
		}

		public void SetCaption(string caption) {
			Change(Shown.With(x => x.Caption=caption.Trim()),isPlaced:false,"caption");
		}

		public void SetShowsDates(bool showsDates) {
			Change(Shown.With(x => x.ShowsDates=showsDates),isPlaced:false,"dates");
		}

		public void SetLabel(BeforeAfterSide side,string label) {
			label=label.Trim();
			if(label=="") {
				return;//the server's word stays
			}
			ComparisonSide comparisonSide=Shown.GetSide(side).With(x => x.Label=label);
			Change(side==BeforeAfterSide.Before ? Shown.With(x => x.Before=comparisonSide) : Shown.With(x => x.After=comparisonSide),isPlaced:false,"label"+side);
		}
		#endregion

		#region Lining up
		public void StartMarking() {
			if(_listMarksAfter.Count>=PlacesMax || _listMarksBefore.Count!=_listMarksAfter.Count) {
				ForgetMarks();
			}
			IsMarking=true;//the places marked before are still there: a third and a fourth make it truer
			Changed?.Invoke(this,EventArgs.Empty);
		}

		public void CancelMarking() {
			IsMarking=false;
			ForgetMarks();
			Changed?.Invoke(this,EventArgs.Empty);
		}

		private void ForgetMarks() {
			_listMarksBefore.Clear();
			_listMarksAfter.Clear();
		}

		///<summary>A click in one of the whole pictures. A second one in the same picture, before the other has its, corrects the first. After the last the server lines them up.</summary>
		public async Task MarkAsync(BeforeAfterSide side,double x,double y,CancellationToken cancellationToken) {
			if(!IsMarking || IsBusy) {
				return;
			}
			List<(double x,double y)> listMarks=side==BeforeAfterSide.Before ? _listMarksBefore : _listMarksAfter;
			List<(double x,double y)> listMarksOther=side==BeforeAfterSide.Before ? _listMarksAfter : _listMarksBefore;
			if(listMarks.Count>listMarksOther.Count) {
				listMarks.RemoveAt(listMarks.Count-1);
			}
			listMarks.Add((x,y));
			if(_listMarksBefore.Count<PlacesMin || _listMarksBefore.Count!=_listMarksAfter.Count) {
				Changed?.Invoke(this,EventArgs.Empty);
				return;
			}
			List<MarkedPlace> listMarkedPlaces=_listMarksBefore.Zip(_listMarksAfter,(before,after) => new MarkedPlace(before.x,before.y,after.x,after.y)).ToList();
			IsMarking=false;
			await LineUpAsync(listMarkedPlaces,cancellationToken);
		}

		private async Task LineUpAsync(IReadOnlyList<MarkedPlace> listMarkedPlaces,CancellationToken cancellationToken) {
			if(IsBusy) {
				return;
			}
			View view=_listViews[_idxShown];
			int revision=view.Revision;
			Comparison comparison=view.Comparison;
			SetBusy(true);
			try {
				Comparison comparisonNew=await _imageSharing.LineUpAsync(Patient.PatNum,comparison.Before.DocNum,comparison.After.DocNum,listMarkedPlaces,cancellationToken);
				if(view.Revision!=revision || !_listViews.Contains(view)) {
					return;
				}
				EndStep();
				KeepForUndo(view,"lineup");
				EndStep();
				view.Comparison=WithFramesOf(comparison,comparisonNew);
				view.Revision++;
				view.IsChanged=true;
			}
			finally {
				SetBusy(false);
			}
		}

		///<summary>The same one with its words, lying as the server has lined it up now. Not sure stays not sure, whoever asked for it.</summary>
		private static Comparison WithFramesOf(Comparison comparison,Comparison comparisonNew) {
			bool isOtherWay=comparisonNew.Before.DocNum!=comparison.Before.DocNum;//the server takes the older one for the before; here a person may have swapped them
			ComparisonSide before=isOtherWay ? comparisonNew.After : comparisonNew.Before;
			ComparisonSide after=isOtherWay ? comparisonNew.Before : comparisonNew.After;
			return comparison.With(x => {
				x.Before=x.Before.With(y => {
					y.Frame=before.Frame;
					y.SizePicture=before.SizePicture;
					y.SourceVersion=before.SourceVersion;
				});
				x.After=x.After.With(y => {
					y.Frame=after.Frame;
					y.SizePicture=after.SizePicture;
					y.SourceVersion=after.SourceVersion;
				});
				x.AspectRatio=comparisonNew.AspectRatio;
				x.StartAt=comparisonNew.StartAt;
				x.LinedUpBy=comparisonNew.LinedUpBy;
				x.IsSure=comparisonNew.IsSure;
				x.Doubt=comparisonNew.Doubt;
				x.Fit=comparisonNew.Fit;
				x.State=comparisonNew.IsSure ? ComparisonState.Made : ComparisonState.ToLookAt;
			});
		}

		///<summary>An image was changed meanwhile: every view as the server has it now, and one that is not kept yet lined up anew. What was done here to how they lie is gone, as it was done to another picture.</summary>
		private async Task ReadAgainAsync(CancellationToken cancellationToken) {
			BeforeAfterData? beforeAfterData=_listViews.Any(x => x.Comparison.ComparisonNum!=0) ? await _imageSharing.ReadAsync(Patient.PatNum,cancellationToken) : null;
			foreach(View view in _listViews.ToList()) {
				Comparison comparison=view.Comparison;
				Comparison? comparisonNew=comparison.ComparisonNum!=0 ? beforeAfterData?.Comparisons.FirstOrDefault(x => x.ComparisonNum==comparison.ComparisonNum)
					: WithFramesOf(comparison,await _imageSharing.LineUpAsync(Patient.PatNum,comparison.Before.DocNum,comparison.After.DocNum,Array.Empty<MarkedPlace>(),cancellationToken));
				if(comparisonNew==null) {//gone meanwhile
					IsEmpty=_listViews.Count==1;
					if(!IsEmpty) {
						_listViews.Remove(view);
					}
					continue;
				}
				view.Comparison=comparisonNew;
				view.IsChanged=false;
				view.ListUndo.Clear();
				view.Revision++;
			}
			if(beforeAfterData!=null) {
				_listShares.Clear();
				_listShares.AddRange(beforeAfterData.Shares);
			}
			IsMarking=false;
			ForgetMarks();
			EndStep();
			_idxShown=Math.Min(_idxShown,_listViews.Count-1);
		}

		private void SetBusy(bool isBusy) {
			IsBusy=isBusy;
			Changed?.Invoke(this,EventArgs.Empty);
		}
		#endregion

		#region Saving
		private IEnumerable<View> GetViewsToSave() {
			return _listViews.Where(x => x.IsChanged || x.Comparison.ComparisonNum==0);
		}

		///<summary>What Share sends: every view that the patient does not see as it is here. One that is kept and unchanged goes by its number, any other whole.</summary>
		public List<ShareItem> GetItemsToShare() {
			return GetViewsToShare().Select(x => x.IsChanged || x.Comparison.ComparisonNum==0 || x.Comparison.Doubt==ComparisonDoubt.ImageChanged//the last is shared only when it is saved again
				? new ShareItem(ShareDo.Share) { Comparison=x.Comparison,Caption=x.Comparison.Caption }
				: new ShareItem(ShareDo.Share) { ComparisonNum=x.Comparison.ComparisonNum,Version=x.Comparison.Version,Caption=x.Comparison.Caption }).ToList();
		}

		///<summary>The main button.</summary>
		public Task PressMainAsync(bool isNotify,CancellationToken cancellationToken) {
			if(!IsMainButtonEnabled) {
				return Task.CompletedTask;
			}
			return Rights.CanShare ? SendAsync(GetItemsToShare(),isNotify,cancellationToken) : SaveWithoutSharingAsync(cancellationToken);
		}

		///<summary>What it says and how it lies is kept for staff. The patient sees nothing of it; what is shared already stays for them as it was.</summary>
		public Task SaveWithoutSharingAsync(CancellationToken cancellationToken) {
			return SendAsync(GetViewsToSave().Select(x => new ShareItem(ShareDo.SaveComparison) { Comparison=x.Comparison }).ToList(),isNotify:false,cancellationToken);
		}

		public Task StopAsync(CancellationToken cancellationToken) {
			return SendAsync(_listViews.Select(x => GetShared(x.Comparison)).OfType<SharedImage>().Select(x => new ShareItem(ShareDo.Stop) { ShareNum=x.ShareNum }).ToList(),isNotify:false,cancellationToken);
		}

		///<summary>The view that is shown: put away or deleted. The next one is shown then; after the last the window closes (IsEmpty).</summary>
		public async Task PutAwayAsync(CancellationToken cancellationToken) {
			if(!CanPutAway) {
				return;
			}
			View view=_listViews[_idxShown];
			ShareDo shareDo=view.Comparison.State==ComparisonState.Made ? ShareDo.DeleteComparison : ShareDo.PutAway;
			if(!await SendAsync(new List<ShareItem> { new ShareItem(shareDo) { ComparisonNum=view.Comparison.ComparisonNum,Version=view.Comparison.Version } },isNotify:false,cancellationToken)) {
				return;
			}
			if(_listViews.Count==1) {
				IsEmpty=true;
			}
			else {
				_listViews.Remove(view);
				ForgetMarks();
				_idxShown=Math.Min(_idxShown,_listViews.Count-1);
			}
			Changed?.Invoke(this,EventArgs.Empty);
		}

		///<summary>False when there was nothing to send. What fails is thrown; everything stays as it is then, and the same press may be repeated.</summary>
		private async Task<bool> SendAsync(List<ShareItem> listShareItems,bool isNotify,CancellationToken cancellationToken) {
			if(IsBusy || listShareItems.Count==0) {
				return false;
			}
			if(_unanswered==null || _unanswered.Value.isNotify!=isNotify || !_unanswered.Value.listItems.SequenceEqual(listShareItems)) {
				_unanswered=(listShareItems,isNotify,Guid.NewGuid());
			}
			SetBusy(true);
			try {
				cancellationToken.ThrowIfCancellationRequested();//who closes the window before this has shared nothing; from here on it is on its way
				SharesSaved sharesSaved=await _imageSharing.SaveAsync(Patient.PatNum,listShareItems,isNotify,_unanswered.Value.key,cancellationToken);
				_unanswered=null;
				Take(sharesSaved,listShareItems);
				return true;
			}
			catch(SourceChangedException) {
				_unanswered=null;
				await ReadAgainAsync(CancellationToken.None);
				throw;
			}
			finally {
				SetBusy(false);
			}
		}

		private void Take(SharesSaved sharesSaved,List<ShareItem> listShareItems) {
			foreach(Comparison comparison in sharesSaved.Comparisons) {
				View? view=_listViews.FirstOrDefault(x => x.Comparison.ComparisonNum==comparison.ComparisonNum)
					??_listViews.FirstOrDefault(x => x.Comparison.ComparisonNum==0 && x.Comparison.Before.DocNum==comparison.Before.DocNum && x.Comparison.After.DocNum==comparison.After.DocNum);
				if(view!=null) {
					view.Comparison=comparison;
					view.IsChanged=false;
					view.ListUndo.Clear();
					view.Revision++;
				}
			}
			foreach(SharedImage sharedImage in sharesSaved.Shares) {
				SharedImage? sharedImageOld=_listShares.FirstOrDefault(x => x.ShareNum==sharedImage.ShareNum);
				_listShares.RemoveAll(x => x.ShareNum==sharedImage.ShareNum);
				_listShares.Add(sharedImage.LookedBy=="" && sharedImageOld!=null ? sharedImage.With(x => x.LookedBy=sharedImageOld.LookedBy) : sharedImage);//the answer to a save has no names
			}
			//Kept for staff only: what the patient sees is the one before, whether the answer says so or not.
			foreach(ShareItem shareItem in listShareItems.Where(x => x.Do==ShareDo.SaveComparison)) {
				int idx=_listShares.FindIndex(x => !x.IsEnded && x.ComparisonNum!=0 && x.ComparisonNum==shareItem.Comparison!.ComparisonNum);
				if(idx>=0) {
					_listShares[idx]=_listShares[idx].With(x => x.HasChanged=true);
				}
			}
		}
		#endregion

		private static string Say(string text) {
			return Lans.g("ImageShares",text);
		}
	}
}
