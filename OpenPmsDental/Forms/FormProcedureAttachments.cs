// CH-AUTO-3 (docs/specs/clearinghouse-automation-program.md, part D): Attachments for the Claim. The procedures completed together, each with
// what its payers need in the OpenPMS API's words, the patient's pictures as Attach Images shows them (dated, with their tooth numbers) with the
// suggestions ticked, and an empty narrative box: the provider chooses and writes. Complete (only the procedure's provider: the API refuses anyone
// else with 403 not_procedure_provider), Save Draft (anyone allowed; putProcedureAttachments) and Later. Opened by the chart's prompt at completion
// (ProcedureAttachmentsPromptL) and by the work list's CompleteAttachments action (ShowForProcedures). The API's calls run in a progress window, off
// the UI thread; the rules are in ProcedureAttachmentsLogic.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Clearinghouse;
using OpenPmsDentalBusiness.Eclaims;

namespace OpenPmsDental {
	public partial class FormProcedureAttachments:FormODBase {
		private ProcedureAttachmentsWindowData _data;
		private readonly ProcedureAttachmentsClient? _procedureAttachmentsClient;
		private readonly long _userProvNum;
		///<summary>The entry shown below the grid, -1 for none.</summary>
		private int _indexShown=-1;
		///<summary>True while the window sets the picker or the narrative itself (not the user's change).</summary>
		private bool _isFilling;
		private readonly Dictionary<long,ThumbnailPicker.Tile> _dictTiles=new Dictionary<long,ThumbnailPicker.Tile>();
		///<summary>Stops the thumbnails loading when the window closes.</summary>
		private readonly CancellationTokenSource _cancellationTokenSource=new CancellationTokenSource();
		///<summary>True once the user chose to close without asking again (Later answered, or everything saved).</summary>
		private bool _isClosingAnswered;

		///<summary>For the window scanner and the gallery: no procedures, nothing read.</summary>
		public FormProcedureAttachments():this(new ProcedureAttachmentsWindowData(),null,0) {
		}

		///<summary>data: read off the UI thread (ProcedureAttachmentsWindowData.Load). procedureAttachmentsClient: null shows the data only (the
		///gallery). userProvNum: the signed-in user's provider, who may complete that provider's procedures.</summary>
		public FormProcedureAttachments(ProcedureAttachmentsWindowData data,ProcedureAttachmentsClient? procedureAttachmentsClient,long userProvNum) {
			InitializeComponent();
			InitializeLayoutManager();
			Lan.F(this);
			_data=data;
			_procedureAttachmentsClient=procedureAttachmentsClient;
			_userProvNum=userProvNum;
		}

		///<summary>The work list's CompleteAttachments action (and any caller with the procedures' numbers): reads the procedures' attachments in a
		///progress window and opens the window, modal. A failure to read (the API not set up, not answering, not serving them) is shown instead.
		///</summary>
		public static void ShowForProcedures(IWin32Window owner,long patNum,List<long> listProcNums) {
			ProcedureAttachmentsClient procedureAttachmentsClient=new ProcedureAttachmentsClient(ApiConnection.GetSession);
			ProcedureAttachmentsWindowData? data=null;
			ProgressWin progressWin=new ProgressWin();
			progressWin.StartingMessage=Lan.g(nameof(FormProcedureAttachments),"Reading the procedures' attachments from the OpenPMS API...");
			progressWin.ActionMain=() => data=LoadData(procedureAttachmentsClient,patNum,listProcNums);
			progressWin.ShowDialog();
			if(progressWin.IsCancelled || data==null) {
				return;
			}
			ShowForData(owner,data,procedureAttachmentsClient);
		}

		///<summary>Off the UI thread: what the window shows (ProcedureAttachmentsWindowData.Load), the capabilities read as the sign-in's session opens.
		///</summary>
		public static ProcedureAttachmentsWindowData LoadData(ProcedureAttachmentsClient procedureAttachmentsClient,long patNum,List<long> listProcNums) {
			return ProcedureAttachmentsWindowData.Load(procedureAttachmentsClient,ApiConnection.GetCapabilitiesOpening,patNum,listProcNums,GetToothText);
		}

		///<summary>On the UI thread: the window for data already read, or its error.</summary>
		public static void ShowForData(IWin32Window? owner,ProcedureAttachmentsWindowData data,ProcedureAttachmentsClient procedureAttachmentsClient) {
			if(data.Error!="") {
				MessageBox.Show(owner,Lan.g(nameof(FormProcedureAttachments),data.Error));
				return;
			}
			if(data.ListEntries.Count==0) {
				MsgBox.Show(nameof(FormProcedureAttachments),"The procedures were not found.");
				return;
			}
			using FormProcedureAttachments formProcedureAttachments=new FormProcedureAttachments(data,procedureAttachmentsClient,Security.CurUser?.ProvNum??0);
			formProcedureAttachments.ShowDialog(owner);
		}

		///<summary>The procedure's tooth, teeth, surface or area as a person reads it.</summary>
		internal static string GetToothText(Procedure procedure) {
			if(!string.IsNullOrEmpty(procedure.ToothNum)) {
				return Tooth.Display(procedure.ToothNum);
			}
			if(!string.IsNullOrEmpty(procedure.ToothRange)) {
				return Tooth.DisplayRange(procedure.ToothRange);
			}
			return procedure.Surf??"";
		}

		private void FormProcedureAttachments_Load(object sender,EventArgs e) {
			thumbnailPicker.FuncScale=x => LayoutManager.Scale(x);
			thumbnailPicker.FuncScaleF=x => LayoutManager.ScaleF(x);
			thumbnailPicker.IsClickToggling=true;
			thumbnailPicker.TextEmpty=Lan.g(this,"This patient has no pictures in the folders chosen for claims (Setup, Definitions, Image Categories).");
			FillData(_data);
		}

		///<summary>Shows the data: the procedures, the pictures (their thumbnails loaded in the background) and the first procedure that waits for its
		///provider. The gallery calls it with its fictional data.</summary>
		private void FillData(ProcedureAttachmentsWindowData data) {
			_data=data;
			FillPictures();
			FillGrid();
			int index=_data.ListEntries.FindIndex(x => ProcedureAttachmentsClient.IsWaitingForProvider(x.State)
				&& ProcedureAttachmentsLogic.CanComplete(x,_userProvNum));
			if(index==-1) {
				index=_data.ListEntries.FindIndex(x => ProcedureAttachmentsClient.IsWaitingForProvider(x.State));
			}
			ShowEntry(index==-1 && _data.ListEntries.Count>0 ? 0 : index);
		}

		private void FillGrid() {
			gridProcs.BeginUpdate();
			gridProcs.Columns.Clear();
			gridProcs.Columns.Add(new GridColumn(Lan.g(gridProcs.TranslationName,"Date"),80));
			gridProcs.Columns.Add(new GridColumn(Lan.g(gridProcs.TranslationName,"Code"),70));
			gridProcs.Columns.Add(new GridColumn(Lan.g(gridProcs.TranslationName,"Tooth"),60));
			gridProcs.Columns.Add(new GridColumn(Lan.g(gridProcs.TranslationName,"Description"),220){ IsWidthDynamic=true });
			gridProcs.Columns.Add(new GridColumn(Lan.g(gridProcs.TranslationName,"Payers Need"),250));
			gridProcs.Columns.Add(new GridColumn(Lan.g(gridProcs.TranslationName,"Provider"),90));
			gridProcs.Columns.Add(new GridColumn(Lan.g(gridProcs.TranslationName,"State"),120));
			gridProcs.ListGridRows.Clear();
			foreach(ProcedureAttachmentsEntry entry in _data.ListEntries) {
				GridRow gridRow=new GridRow();
				gridRow.Cells.Add(entry.ProcDate.ToShortDateString());
				gridRow.Cells.Add(entry.ProcCode);
				gridRow.Cells.Add(entry.ToothText);
				gridRow.Cells.Add(entry.Descript);
				gridRow.Cells.Add(entry.Attachments==null ? entry.ReadError : ProcedureAttachmentsLogic.GetNeedsShort(entry.Attachments));
				gridRow.Cells.Add(GetProviderAbbr(entry.ProvNum));
				gridRow.Cells.Add(Lan.g(this,ProcedureAttachmentsLogic.GetStateText(entry)));
				gridRow.Tag=entry;
				gridProcs.ListGridRows.Add(gridRow);
			}
			gridProcs.EndUpdate();
		}

		///<summary>The provider's abbreviation; "" when the provider cache has none (the gallery's window has no database).</summary>
		private static string GetProviderAbbr(long provNum) {
			string abbr="";
			ODException.SwallowAnyException(() => abbr=Providers.GetAbbr(provNum));
			return abbr;
		}

		///<summary>The patient's pictures as Attach Images shows them (ClaimAttachPictures: under their folders, newest first, dated, with their tooth
		///numbers); images and DICOM files only, the files a claim can carry.</summary>
		private void FillPictures() {
			List<ClaimAttachPictureGroup> listGroups=ClaimAttachPictures.Build(_data.ListDocuments,_data.ListDefsFolders,_data.ListFolderNumsChosen,
				_data.DictMountItems,IsAttachable,x => x.ToShortDateString(),FormatTeeth,Lan.g(this,"Other"));
			List<ThumbnailPicker.Group> listPickerGroups=new List<ThumbnailPicker.Group>();
			_dictTiles.Clear();
			foreach(ClaimAttachPictureGroup claimAttachPictureGroup in listGroups) {
				ThumbnailPicker.Group group=new ThumbnailPicker.Group();
				group.Title=claimAttachPictureGroup.FolderName;
				foreach(ClaimAttachPicture claimAttachPicture in claimAttachPictureGroup.ListPictures) {
					ThumbnailPicker.Tile tile=new ThumbnailPicker.Tile();
					tile.Tag=claimAttachPicture.Document;
					tile.Line1=claimAttachPicture.DateText;
					tile.Line2=claimAttachPicture.TeethText;
					group.ListTiles.Add(tile);
					_dictTiles[claimAttachPicture.Document.DocNum]=tile;
				}
				listPickerGroups.Add(group);
			}
			_isFilling=true;
			thumbnailPicker.SetGroups(listPickerGroups);
			_isFilling=false;
			if(_data.PatFolder!="") {
				_=LoadThumbnailsAsync(thumbnailPicker.ListTiles.ToList(),thumbnailPicker.SizePicture);//its own catch
			}
		}

		private static bool IsAttachable(string fileName) {
			return ImageHelper.HasImageExtension(fileName) || ClaimAttachDicom.IsDicomFileName(fileName);
		}

		///<summary>Tooth numbers in the practice's numbering; as stored when the preferences cannot be read (the gallery's window).</summary>
		private static string FormatTeeth(string toothNumbers) {
			string text=toothNumbers;
			ODException.SwallowAnyException(() => text=Tooth.DisplayRange(toothNumbers));
			return text;
		}

		///<summary>Each tile's thumbnail, made off the UI thread (as Attach Images makes them) and handed to the picker on it.</summary>
		private async System.Threading.Tasks.Task LoadThumbnailsAsync(List<ThumbnailPicker.Tile> listTiles,int sizePicture) {
			try {
				CancellationToken cancellationToken=_cancellationTokenSource.Token;
				string patFolder=_data.PatFolder;
				Color colorBack=UiTheme.SurfaceSubtle;
				foreach(ThumbnailPicker.Tile tile in listTiles) {
					if(cancellationToken.IsCancellationRequested) {
						return;
					}
					Document document=(Document)tile.Tag!;
					Bitmap? bitmapFitted=await System.Threading.Tasks.Task.Run(() => FormImageSelectClaimAttach.MakeThumbnail(document,patFolder,sizePicture,colorBack),
						cancellationToken);
					if(cancellationToken.IsCancellationRequested || IsDisposed) {
						bitmapFitted?.Dispose();
						return;
					}
					thumbnailPicker.SetBitmap(tile,bitmapFitted,bitmapFitted==null ? Lan.g(this,"No picture") : "");
				}
			}
			catch(OperationCanceledException) {
				//the window closed
			}
			catch(ObjectDisposedException ex) {
				Logger.WriteLine("CH-AUTO-3: thumbnails of patient "+_data.PatNum+" stopped, the window closed: "+ex.GetType().Name,"ClaimAttach");
			}
		}

		///<summary>Shows the entry's needs, its ticked pictures and its narrative, and selects its row.</summary>
		private void ShowEntry(int index) {
			_indexShown=index;
			ProcedureAttachmentsEntry? entry=GetEntryShown();
			_isFilling=true;
			try {
				if(index>-1 && gridProcs.GetSelectedIndex()!=index) {
					gridProcs.SetSelected(index,true);
				}
				thumbnailPicker.SetSelected(entry==null ? new List<ThumbnailPicker.Tile>()
					: entry.ListDocNumsChosen.Where(x => _dictTiles.ContainsKey(x)).Select(x => _dictTiles[x]).ToList());
				textNarrative.Text=entry?.Narrative??"";
			}
			finally {
				_isFilling=false;
			}
			labelNeeds.Text=GetNeedsText(entry);
			SetButtons();
		}

		private ProcedureAttachmentsEntry? GetEntryShown() {
			if(_indexShown<0 || _indexShown>=_data.ListEntries.Count) {
				return null;
			}
			return _data.ListEntries[_indexShown];
		}

		private string GetNeedsText(ProcedureAttachmentsEntry? entry) {
			if(entry==null) {
				return "";
			}
			string title=entry.ProcCode+(entry.ToothText=="" ? "" : " "+Lan.g(this,"tooth")+" "+entry.ToothText)+" ("+entry.ProcDate.ToShortDateString()+"): ";
			if(entry.Attachments==null) {
				return title+entry.ReadError;
			}
			string text=title+Lan.g(this,"what the payers need")+"\r\n"+ProcedureAttachmentsLogic.GetNeedsText(entry.Attachments);
			if(entry.Attachments.Missing.Count>0 && entry.State!=ProcedureAttachmentsClient.StateCompleted) {
				text+="\r\n"+Lan.g(this,"Still missing")+": "+ProcedureAttachmentsLogic.GetMissingText(entry.Attachments.Missing);
			}
			return text;
		}

		///<summary>Complete for the procedure's provider only (the hint says who else may not); Save Draft while anything is unsaved.</summary>
		private void SetButtons() {
			ProcedureAttachmentsEntry? entry=GetEntryShown();
			butComplete.Enabled=entry!=null && ProcedureAttachmentsLogic.CanComplete(entry,_userProvNum);
			butSaveDraft.Enabled=_data.ListEntries.Any(x => x.IsChanged && x.Attachments!=null);
			string notOffered=entry==null ? "" : ProcedureAttachmentsLogic.GetCompleteNotOfferedText(entry,_userProvNum,GetProviderAbbr(entry.ProvNum));
			labelHint.Text=notOffered!="" ? Lan.g(this,notOffered)
				: Lan.g(this,"Click a picture to tick it or clear it. Ticked for you: the newest bitewing, periapical and panoramic of the procedure's teeth "
					+"from the 12 months before it.");
		}

		private void gridProcs_SelectionCommitted(object sender,EventArgs e) {
			int index=gridProcs.GetSelectedIndex();
			if(index==-1 || index==_indexShown) {
				return;
			}
			ShowEntry(index);
		}

		private void thumbnailPicker_SelectionChanged(object sender,EventArgs e) {
			ProcedureAttachmentsEntry? entry=GetEntryShown();
			if(_isFilling || entry==null || entry.Attachments==null) {
				return;
			}
			//the ticks shown, and any chosen picture the picker does not show (a file of another kind, a folder not chosen for claims) kept
			List<long> listDocNumsShown=thumbnailPicker.GetSelected().Select(x => ((Document)x.Tag!).DocNum).ToList();
			entry.ListDocNumsChosen=entry.ListDocNumsChosen.Where(x => !_dictTiles.ContainsKey(x)).Concat(listDocNumsShown).Distinct().ToList();
			OnEntryEdited(entry);
		}

		private void textNarrative_TextChanged(object sender,EventArgs e) {
			ProcedureAttachmentsEntry? entry=GetEntryShown();
			if(_isFilling || entry==null || entry.Attachments==null) {
				return;
			}
			entry.Narrative=textNarrative.Text;
			OnEntryEdited(entry);
		}

		private void OnEntryEdited(ProcedureAttachmentsEntry entry) {
			bool isChangedBefore=entry.IsChanged;
			entry.IsChanged=ProcedureAttachmentsLogic.IsChanged(entry.Attachments!,entry.ListDocNumsChosen,entry.Narrative);
			if(isChangedBefore!=entry.IsChanged) {
				RefreshRow(_indexShown);
			}
			SetButtons();
		}

		private void RefreshRow(int index) {
			if(index<0 || index>=gridProcs.ListGridRows.Count) {
				return;
			}
			ProcedureAttachmentsEntry entry=_data.ListEntries[index];
			gridProcs.BeginUpdate();
			gridProcs.ListGridRows[index].Cells[4].Text=entry.Attachments==null ? entry.ReadError : ProcedureAttachmentsLogic.GetNeedsShort(entry.Attachments);
			gridProcs.ListGridRows[index].Cells[6].Text=Lan.g(this,ProcedureAttachmentsLogic.GetStateText(entry));
			gridProcs.EndUpdate();
			gridProcs.SetSelected(_indexShown,true);
		}

		///<summary>Saves and completes the procedure shown, as its provider; then the next procedure waiting for this provider, or closes when none is
		///left and nothing is unsaved.</summary>
		private void butComplete_Click(object sender,EventArgs e) {
			ProcedureAttachmentsEntry? entry=GetEntryShown();
			if(entry==null || _procedureAttachmentsClient==null || !ProcedureAttachmentsLogic.CanComplete(entry,_userProvNum)) {
				return;
			}
			string error="";
			ProcedureAttachmentsClient procedureAttachmentsClient=_procedureAttachmentsClient;
			ProgressWin progressWin=new ProgressWin();
			progressWin.StartingMessage=Lan.g(this,"Completing the attachments through the OpenPMS API...");
			progressWin.ActionMain=() => error=ProcedureAttachmentsLogic.Complete(procedureAttachmentsClient,entry);
			progressWin.ShowDialog();
			RefreshRow(_indexShown);
			ShowEntry(_indexShown);
			if(error!="") {
				MessageBox.Show(this,Lan.g(this,error));//the API's own words for a refusal
				return;
			}
			int indexNext=_data.ListEntries.FindIndex(x => ProcedureAttachmentsClient.IsWaitingForProvider(x.State) && ProcedureAttachmentsLogic.CanComplete(x,_userProvNum));
			if(indexNext>-1) {
				ShowEntry(indexNext);
				return;
			}
			if(!_data.ListEntries.Any(x => x.IsEdited && x.IsChanged)) {
				_isClosingAnswered=true;
				DialogResult=DialogResult.OK;
			}
		}

		private void butSaveDraft_Click(object sender,EventArgs e) {
			if(SaveDrafts()) {
				_isClosingAnswered=true;
				DialogResult=DialogResult.OK;
			}
		}

		///<summary>Saves every procedure's unsaved choice as a draft; false (after showing why) when one could not be saved.</summary>
		private bool SaveDrafts() {
			if(_procedureAttachmentsClient==null) {
				return false;
			}
			List<ProcedureAttachmentsEntry> listEntries=_data.ListEntries.FindAll(x => x.IsChanged && x.Attachments!=null);
			List<string> listErrors=new List<string>();
			ProcedureAttachmentsClient procedureAttachmentsClient=_procedureAttachmentsClient;
			ProgressWin progressWin=new ProgressWin();
			progressWin.StartingMessage=Lan.g(this,"Saving the attachments through the OpenPMS API...");
			progressWin.ActionMain=() => {
				foreach(ProcedureAttachmentsEntry entry in listEntries) {
					string error=ProcedureAttachmentsLogic.SaveDraft(procedureAttachmentsClient,entry);
					if(error!="") {
						listErrors.Add(entry.ProcCode+": "+error);
					}
				}
			};
			progressWin.ShowDialog();
			FillGrid();
			ShowEntry(_indexShown);
			if(listErrors.Count>0) {
				MessageBox.Show(this,string.Join("\r\n",listErrors.Distinct()));
				return false;
			}
			return true;
		}

		private void butLater_Click(object sender,EventArgs e) {
			Close();
		}

		///<summary>Later or the window's close: when the user changed a choice, asks whether to keep it as a draft (Yes saves, No leaves it, Cancel
		///stays). What was not completed stays on the work list for the provider.</summary>
		private void FormProcedureAttachments_FormClosing(object sender,FormClosingEventArgs e) {
			if(!_isClosingAnswered && _procedureAttachmentsClient!=null && _data.ListEntries.Any(x => x.IsEdited && x.IsChanged)) {
				DialogResult dialogResult=MessageBox.Show(this,Lan.g(this,"Keep your choice as a draft? The provider completes it later from the work list."),
					Text,MessageBoxButtons.YesNoCancel);
				if(dialogResult==DialogResult.Cancel || (dialogResult==DialogResult.Yes && !SaveDrafts())) {
					e.Cancel=true;
					return;
				}
				_isClosingAnswered=true;
			}
			_cancellationTokenSource.Cancel();
		}
	}
}
