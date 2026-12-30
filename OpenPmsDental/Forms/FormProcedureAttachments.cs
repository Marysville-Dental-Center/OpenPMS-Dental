// CH-AUTO-3 (docs/specs/clearinghouse-automation-program.md, part D): Attachments for the Claim. The procedures completed together, each with
// what its payers need in the OpenPMS API's words, the patient's pictures as Attach Images shows them (dated, with their tooth numbers) with the
// suggestions ticked, and an empty narrative box: the provider chooses and writes. Complete (only the procedure's provider: the API refuses anyone
// else with 403 not_procedure_provider), Save Draft (anyone allowed; putProcedureAttachments) and Later. Opened by the chart's prompt at completion
// (ProcedureAttachmentsPromptL) and by the work list's CompleteAttachments action (ShowForProcedures). The API's calls run in a progress window, off
// the UI thread; the rules are in ProcedureAttachmentsLogic.
// PROC-ATTACH-UX (docs/specs/procedure-attachments-flow.md): one row for the procedures on one tooth (or area) with one date and provider that
// wait for the provider, sharing one choice and one narrative (ProcedureAttachmentsRows), split and joined by Separately for each procedure; only
// the procedures that need something; a title line; headers naming the row; a large preview of the picture under the mouse or last clicked (as
// Attach Images draws it); a tick on ticked pictures; what the payers need with what is chosen on screen; the line when no X-ray is suggested and
// Refresh; the narrative in the program's text box (spell check, Quick Paste of the Claim phrases) with a Quick Paste button. The three buttons and
// the question on closing are as they were (owner, 2026-12-19: "Keep all three").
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
		///<summary>PROC-ATTACH-UX: the grid's rows, one procedure or several sharing one choice.</summary>
		private List<ProcedureAttachmentsRow> _listRows=new List<ProcedureAttachmentsRow>();
		///<summary>The row shown below the grid, -1 for none.</summary>
		private int _indexShown=-1;
		///<summary>True while the window sets the picker or the narrative itself (not the user's change).</summary>
		private bool _isFilling;
		private readonly Dictionary<long,ThumbnailPicker.Tile> _dictTiles=new Dictionary<long,ThumbnailPicker.Tile>();
		///<summary>Stops the thumbnails and the preview loading when the window closes.</summary>
		private readonly CancellationTokenSource _cancellationTokenSource=new CancellationTokenSource();
		///<summary>True once the user chose to close without asking again (Later answered, or everything saved).</summary>
		private bool _isClosingAnswered;
		///<summary>PROC-ATTACH-UX: the picture last clicked (the preview returns to it when the mouse leaves the pictures), and the one previewed.</summary>
		private ThumbnailPicker.Tile? _tileClicked;
		private long _docNumPreview;
		///<summary>Counts the previews asked for; only the newest one is shown.</summary>
		private int _countPreviews;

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
			if(data.ListEntries.All(x => x.State==ProcedureAttachmentsClient.StateNotNeeded)) {
				MsgBox.Show(nameof(FormProcedureAttachments),"The payers need no pictures or narrative for these procedures.");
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
			pictureBoxPreview.BackColor=UiTheme.SurfaceSubtle;
			FillData(_data);
		}

		///<summary>Shows the data: the rows (ProcedureAttachmentsRows.Build: the procedures that need nothing left out, those of one tooth sharing a row),
		///the pictures (their thumbnails loaded in the background) and the first row that waits for its provider. The gallery calls it with its
		///fictional data.</summary>
		private void FillData(ProcedureAttachmentsWindowData data) {
			_data=data;
			_listRows=ProcedureAttachmentsRows.Build(_data.ListEntries);
			FillPictures();
			FillGrid();
			int index=_listRows.FindIndex(x => x.ListEntries.Any(y => ProcedureAttachmentsClient.IsWaitingForProvider(y.State)
				&& ProcedureAttachmentsLogic.CanComplete(y,_userProvNum)));
			if(index==-1) {
				index=_listRows.FindIndex(x => x.ListEntries.Any(y => ProcedureAttachmentsClient.IsWaitingForProvider(y.State)));
			}
			ShowRow(index==-1 && _listRows.Count>0 ? 0 : index);
		}

		private void FillGrid() {
			gridProcs.BeginUpdate();
			gridProcs.Title=Lan.g(this,ProcedureAttachmentsRows.GetTitleLine(_listRows));
			gridProcs.Columns.Clear();
			gridProcs.Columns.Add(new GridColumn(Lan.g(gridProcs.TranslationName,"Date"),80));
			gridProcs.Columns.Add(new GridColumn(Lan.g(gridProcs.TranslationName,"Code"),100));
			gridProcs.Columns.Add(new GridColumn(Lan.g(gridProcs.TranslationName,"Tooth"),60));
			gridProcs.Columns.Add(new GridColumn(Lan.g(gridProcs.TranslationName,"Description"),300){ IsWidthDynamic=true });
			gridProcs.Columns.Add(new GridColumn(Lan.g(gridProcs.TranslationName,"Payers Need"),250));
			gridProcs.Columns.Add(new GridColumn(Lan.g(gridProcs.TranslationName,"Provider"),90));
			gridProcs.Columns.Add(new GridColumn(Lan.g(gridProcs.TranslationName,"State"),150));
			gridProcs.ListGridRows.Clear();
			foreach(ProcedureAttachmentsRow row in _listRows) {
				GridRow gridRow=new GridRow();
				gridRow.Cells.Add(row.First.ProcDate.ToShortDateString());
				gridRow.Cells.Add(row.Codes);
				gridRow.Cells.Add(row.First.ToothText);
				gridRow.Cells.Add(string.Join("; ",row.ListEntries.Select(x => x.Descript).Distinct()));
				gridRow.Cells.Add(GetNeedsCell(row));
				gridRow.Cells.Add(GetProviderAbbr(row.First.ProvNum));
				gridRow.Cells.Add(Lan.g(this,ProcedureAttachmentsRows.GetStateText(row)));
				gridRow.Tag=row;
				gridProcs.ListGridRows.Add(gridRow);
			}
			gridProcs.EndUpdate();
		}

		private static string GetNeedsCell(ProcedureAttachmentsRow row) {
			ProcedureAttachmentsEntry? entryNotRead=row.ListEntries.FirstOrDefault(x => x.Attachments==null);
			return entryNotRead!=null ? entryNotRead.ReadError : ProcedureAttachmentsLogic.GetNeedsShort(row.ListAttachments);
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
			_tileClicked=null;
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
			thumbnailPicker.TextEmpty=_data.ErrorPictures!="" ? Lan.g(this,"The images cannot be shown now.")+"\r\n"+_data.ErrorPictures
				: Lan.g(this,"This patient has no pictures in the folders chosen for claims (Setup, Definitions, Image Categories).");
			_isFilling=true;
			thumbnailPicker.SetGroups(listPickerGroups);
			_isFilling=false;
			if(_data.PatFolder!="" || _data.DictPictureRows!=null) {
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
				Dictionary<long,OpenPmsDentalBusiness.Api.ClaimsArea.ClaimAttachPictureRow>? dictPictureRows=_data.DictPictureRows;
				Color colorBack=UiTheme.SurfaceSubtle;
				foreach(ThumbnailPicker.Tile tile in listTiles) {
					if(cancellationToken.IsCancellationRequested) {
						return;
					}
					Document document=(Document)tile.Tag!;
					Bitmap? bitmapFitted=await System.Threading.Tasks.Task.Run(() => dictPictureRows==null ? FormImageSelectClaimAttach.MakeThumbnail(document,patFolder,sizePicture,colorBack)
						: FormImageSelectClaimAttach.Reads_MakeThumbnail(dictPictureRows[document.DocNum],0,sizePicture,colorBack),cancellationToken);
					if(cancellationToken.IsCancellationRequested || IsDisposed) {
						bitmapFitted?.Dispose();
						return;
					}
					if(!thumbnailPicker.ListTiles.Contains(tile)) {
						bitmapFitted?.Dispose();
						return;//Refresh showed the pictures again; their own load runs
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

		#region The row shown
		///<summary>Shows the row's needs, its ticked pictures and its narrative, and selects it.</summary>
		private void ShowRow(int index) {
			_indexShown=index;
			ProcedureAttachmentsRow? row=GetRowShown();
			_isFilling=true;
			try {
				if(index>-1 && gridProcs.GetSelectedIndex()!=index) {
					gridProcs.SetSelected(index,true);
				}
				thumbnailPicker.SetSelected(row==null ? new List<ThumbnailPicker.Tile>()
					: row.First.ListDocNumsChosen.Where(x => _dictTiles.ContainsKey(x)).Select(x => _dictTiles[x]).ToList());
				textNarrative.Text=row?.First.Narrative??"";
				textNarrative.ReadOnly=row==null || row.First.Attachments==null;
			}
			finally {
				_isFilling=false;
			}
			FillTexts();
			SetButtons();
		}

		private ProcedureAttachmentsRow? GetRowShown() {
			if(_indexShown<0 || _indexShown>=_listRows.Count) {
				return null;
			}
			return _listRows[_indexShown];
		}

		///<summary>The needs, the pictures' and the narrative's headers and the no-X-ray line, from the choice on screen.</summary>
		private void FillTexts() {
			ProcedureAttachmentsRow? row=GetRowShown();
			labelNeeds.Text=GetNeedsText(row);
			int countTicked=row==null ? 0 : row.First.ListDocNumsChosen.Count;
			string pictures=Lan.g(this,ProcedureAttachmentsRows.GetPicturesHeader(row,countTicked));
			string noXray=row==null ? "" : ProcedureAttachmentsRows.GetNoXrayText(row);
			labelPictures.Text=noXray=="" ? pictures : pictures+"\r\n"+Lan.g(this,noXray);
			labelNarrative.Text=Lan.g(this,ProcedureAttachmentsRows.GetNarrativeHeader(row));
		}

		private string GetNeedsText(ProcedureAttachmentsRow? row) {
			if(row==null) {
				return "";
			}
			string place=ProcedureAttachmentsRows.GetPlaceText(row.First);
			string title=row.Codes+(place=="" ? "" : " "+Lan.g(this,place))+" ("+row.First.ProcDate.ToShortDateString()+"): ";
			ProcedureAttachmentsEntry? entryNotRead=row.ListEntries.FirstOrDefault(x => x.Attachments==null);
			if(entryNotRead!=null) {
				return title+entryNotRead.ReadError;
			}
			List<string> listLines=new List<string>();
			listLines.Add(title+Lan.g(this,"what the payers need"));
			listLines.Add(ProcedureAttachmentsLogic.GetNeedsText(row.ListAttachments));
			string now=ProcedureAttachmentsRows.GetNeedsNowText(row,row.First.ListDocNumsChosen.Count,row.First.Narrative);
			if(now!="") {
				listLines.Add(Lan.g(this,now));
			}
			string check=ProcedureAttachmentsRows.GetCheckText(row);
			if(check!="") {
				listLines.Add(Lan.g(this,check));
			}
			return string.Join("\r\n",listLines);
		}

		///<summary>Complete when the user may complete one of the row's procedures (the hint says who else may not); Save Draft while anything is
		///unsaved; Separately for each procedure when the row's procedures may share.</summary>
		private void SetButtons() {
			ProcedureAttachmentsRow? row=GetRowShown();
			butComplete.Enabled=row!=null && row.ListEntries.Any(x => ProcedureAttachmentsLogic.CanComplete(x,_userProvNum));
			butSaveDraft.Enabled=_listRows.SelectMany(x => x.ListEntries).Any(x => x.IsChanged && x.Attachments!=null);
			butQuickPaste.Enabled=row!=null && row.First.Attachments!=null;
			checkSeparately.Enabled=row!=null && ProcedureAttachmentsRows.CanSeparate(_listRows,row);
			checkSeparately.Checked=row!=null && ProcedureAttachmentsRows.IsSeparated(_listRows,row);
			string notOffered=row==null ? "" : ProcedureAttachmentsLogic.GetCompleteNotOfferedText(row.First,_userProvNum,GetProviderAbbr(row.First.ProvNum));
			labelHint.Text=notOffered!="" ? Lan.g(this,notOffered)
				: Lan.g(this,"Click a picture to tick it or clear it; point at one to see it large. Ticked for you: the newest bitewing, periapical and "
					+"panoramic of the procedure's teeth from the last 12 months.");
		}

		private void gridProcs_SelectionCommitted(object sender,EventArgs e) {
			int index=gridProcs.GetSelectedIndex();
			if(index==-1 || index==_indexShown) {
				return;
			}
			ShowRow(index);
		}

		private void thumbnailPicker_SelectionChanged(object sender,EventArgs e) {
			ProcedureAttachmentsRow? row=GetRowShown();
			if(_isFilling || row==null || row.First.Attachments==null) {
				return;
			}
			//the ticks shown, and any chosen picture the picker does not show (a file of another kind, a folder not chosen for claims) kept
			ProcedureAttachmentsRows.SetPictures(row,thumbnailPicker.GetSelected().Select(x => ((Document)x.Tag!).DocNum),x => _dictTiles.ContainsKey(x));
			OnRowEdited();
		}

		private void textNarrative_TextChanged(object sender,EventArgs e) {
			ProcedureAttachmentsRow? row=GetRowShown();
			if(_isFilling || row==null || row.First.Attachments==null) {
				return;
			}
			ProcedureAttachmentsRows.SetNarrative(row,textNarrative.Text);
			OnRowEdited();
		}

		private void OnRowEdited() {
			RefreshRow(_indexShown);
			FillTexts();
			SetButtons();
		}

		private void RefreshRow(int index) {
			if(index<0 || index>=gridProcs.ListGridRows.Count || index>=_listRows.Count) {
				return;
			}
			ProcedureAttachmentsRow row=_listRows[index];
			string needs=GetNeedsCell(row);
			string state=Lan.g(this,ProcedureAttachmentsRows.GetStateText(row));
			if(gridProcs.ListGridRows[index].Cells[4].Text==needs && gridProcs.ListGridRows[index].Cells[6].Text==state) {
				return;
			}
			gridProcs.BeginUpdate();
			gridProcs.ListGridRows[index].Cells[4].Text=needs;
			gridProcs.ListGridRows[index].Cells[6].Text=state;
			gridProcs.EndUpdate();
			gridProcs.SetSelected(_indexShown,true);
		}
		#endregion The row shown

		#region Separately for each procedure
		private void checkSeparately_Click(object sender,EventArgs e) {
			SetSeparately(checkSeparately.Checked);
		}

		///<summary>Splits the row shown into one row per procedure (each keeping the shared choice), or joins its procedures again when their choices
		///are the same; when they differ, says so and leaves them apart.</summary>
		private void SetSeparately(bool isSeparate) {
			ProcedureAttachmentsRow? row=GetRowShown();
			if(row==null) {
				return;
			}
			if(isSeparate) {
				if(row.IsShared) {
					int indexFirst=ProcedureAttachmentsRows.Split(_listRows,_indexShown);
					FillGrid();
					ShowRow(indexFirst);
				}
				return;
			}
			if(!ProcedureAttachmentsRows.Join(_listRows,_indexShown,out int indexJoined)) {
				MsgBox.Show(this,"These procedures have different pictures or narratives. Make them the same to share them, or keep them separate.");
				SetButtons();
				return;
			}
			FillGrid();
			ShowRow(indexJoined);
		}
		#endregion Separately for each procedure

		#region Preview
		private void thumbnailPicker_MouseMove(object sender,MouseEventArgs e) {
			ThumbnailPicker.Tile? tile=thumbnailPicker.GetTileAt(e.Location);
			if(tile?.Tag is Document document && document.DocNum!=_docNumPreview) {
				ShowPreview(tile);
			}
		}

		private void thumbnailPicker_MouseLeave(object sender,EventArgs e) {
			if(_tileClicked!=null && _tileClicked.Tag is Document document && document.DocNum!=_docNumPreview) {
				ShowPreview(_tileClicked);
			}
		}

		private void thumbnailPicker_MouseDown(object sender,MouseEventArgs e) {
			ThumbnailPicker.Tile? tile=thumbnailPicker.GetTileAt(e.Location);
			if(tile?.Tag is Document) {
				_tileClicked=tile;
				ShowPreview(tile);
			}
		}

		///<summary>The tile's picture large, as Attach Images previews it (FormImageSelectClaimAttach.MakePreview: as the claim would get it), read off
		///the UI thread; only the newest one asked for is shown. Its date and teeth above it.</summary>
		private void ShowPreview(ThumbnailPicker.Tile tile) {
			Document document=(Document)tile.Tag!;
			_docNumPreview=document.DocNum;
			string caption=tile.Line1+(tile.Line2=="" ? "" : ", "+tile.Line2);
			_=ShowPreviewAsync(document,caption);//its own catch
		}

		private async System.Threading.Tasks.Task ShowPreviewAsync(Document document,string caption) {
			int countPreview=++_countPreviews;
			string patFolder=_data.PatFolder;
			bool isReadThroughApi=_data.DictPictureRows!=null;
			if(patFolder=="" && !isReadThroughApi) {
				SetPreview(null,caption);
				return;
			}
			try {
				CancellationToken cancellationToken=_cancellationTokenSource.Token;
				Bitmap? bitmap=await System.Threading.Tasks.Task.Run(() => isReadThroughApi ? FormImageSelectClaimAttach.Reads_MakePreview(document.PatNum,0,document.DocNum)
					: FormImageSelectClaimAttach.MakePreview(document,patFolder),cancellationToken);
				if(countPreview!=_countPreviews || IsDisposed || cancellationToken.IsCancellationRequested) {
					bitmap?.Dispose();
					return;
				}
				SetPreview(bitmap,bitmap==null ? caption+" ("+Lan.g(this,"no picture")+")" : caption);
			}
			catch(OperationCanceledException) {
				//the window closed
			}
			catch(ObjectDisposedException ex) {
				Logger.WriteLine("PROC-ATTACH-UX: no preview for document "+document.DocNum+", the window closed: "+ex.GetType().Name,"ClaimAttach");
			}
		}

		///<summary>The preview's picture (owned by the window from here; the one before is disposed) and its caption.</summary>
		private void SetPreview(Bitmap? bitmap,string caption) {
			Image? imageOld=pictureBoxPreview.Image;
			pictureBoxPreview.Image=bitmap;
			imageOld?.Dispose();
			labelPreview.Text=caption;
		}
		#endregion Preview

		#region Narrative
		///<summary>The provider's own phrases (Quick Paste, the Claim category Edit Claim's note uses), inserted at the caret.</summary>
		private void butQuickPaste_Click(object sender,EventArgs e) {
			textNarrative.Focus();
			textNarrative.ShowQuickPaste();
		}
		#endregion Narrative

		#region Refresh
		///<summary>Reads the procedures' attachments and the patient's pictures again (a picture just taken in Imaging), and ticks the API's new
		///suggestions where no picture was chosen; a choice made and the narrative typed are kept.</summary>
		private void butRefresh_Click(object sender,EventArgs e) {
			if(_procedureAttachmentsClient==null) {
				return;
			}
			string error="";
			ProcedureAttachmentsClient procedureAttachmentsClient=_procedureAttachmentsClient;
			List<ProcedureAttachmentsRow> listRows=_listRows;
			ProcedureAttachmentsWindowData data=_data;
			ProgressWin progressWin=new ProgressWin();
			progressWin.StartingMessage=Lan.g(this,"Reading the attachments and pictures again...");
			progressWin.ActionMain=() => {
				error=ProcedureAttachmentsRows.Refresh(procedureAttachmentsClient,listRows);
				data.ReadPicturesAgain();
			};
			progressWin.ShowDialog();
			ProcedureAttachmentsRows.SplitWhereTheyDiffer(_listRows);
			int index=Math.Min(_indexShown,_listRows.Count-1);
			FillPictures();
			FillGrid();
			ShowRow(index);
			if(error!="") {
				MessageBox.Show(this,error);
			}
		}
		#endregion Refresh

		#region Complete, Save Draft, Later
		///<summary>Saves and completes the row's procedures, as their provider, one after another in the row's order; then the next row waiting for
		///this provider, or closes when none is left and nothing is unsaved. A refusal is shown in the API's words, naming the procedure; the others
		///stay completed and the row splits to show each one's state.</summary>
		private void butComplete_Click(object sender,EventArgs e) {
			ProcedureAttachmentsRow? row=GetRowShown();
			if(row==null || _procedureAttachmentsClient==null || !row.ListEntries.Any(x => ProcedureAttachmentsLogic.CanComplete(x,_userProvNum))) {
				return;
			}
			string error="";
			ProcedureAttachmentsClient procedureAttachmentsClient=_procedureAttachmentsClient;
			long userProvNum=_userProvNum;
			ProgressWin progressWin=new ProgressWin();
			progressWin.StartingMessage=Lan.g(this,"Completing the attachments through the OpenPMS API...");
			progressWin.ActionMain=() => error=ProcedureAttachmentsRows.Complete(procedureAttachmentsClient,row,userProvNum);
			progressWin.ShowDialog();
			ProcedureAttachmentsRows.SplitWhereTheyDiffer(_listRows);
			FillGrid();
			ShowRow(_indexShown);
			if(error!="") {
				MessageBox.Show(this,error);//the API's own words for a refusal
				return;
			}
			int indexNext=_listRows.FindIndex(x => x.ListEntries.Any(y => ProcedureAttachmentsClient.IsWaitingForProvider(y.State)
				&& ProcedureAttachmentsLogic.CanComplete(y,_userProvNum)));
			if(indexNext>-1) {
				ShowRow(indexNext);
				return;
			}
			if(!_listRows.SelectMany(x => x.ListEntries).Any(x => x.IsEdited && x.IsChanged)) {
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

		///<summary>Saves every procedure's unsaved choice as a draft (a shared choice for each of its procedures); false (after showing why) when one
		///could not be saved.</summary>
		private bool SaveDrafts() {
			if(_procedureAttachmentsClient==null) {
				return false;
			}
			List<ProcedureAttachmentsEntry> listEntries=_listRows.SelectMany(x => x.ListEntries).Where(x => x.IsChanged && x.Attachments!=null).ToList();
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
			ProcedureAttachmentsRows.SplitWhereTheyDiffer(_listRows);
			FillGrid();
			ShowRow(_indexShown);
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
			if(!_isClosingAnswered && _procedureAttachmentsClient!=null && _listRows.SelectMany(x => x.ListEntries).Any(x => x.IsEdited && x.IsChanged)) {
				DialogResult dialogResult=MessageBox.Show(this,Lan.g(this,"Keep your choice as a draft? The provider completes it later from the work list."),
					Text,MessageBoxButtons.YesNoCancel);
				if(dialogResult==DialogResult.Cancel || (dialogResult==DialogResult.Yes && !SaveDrafts())) {
					e.Cancel=true;
					return;
				}
				_isClosingAnswered=true;
			}
			_cancellationTokenSource.Cancel();
			SetPreview(null,"");
		}
		#endregion Complete, Save Draft, Later
	}
}
