using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.ImagesArea;

namespace OpenPmsDental {
	public partial class FormMedicationReconcile:FormODBase {
		public Patient PatientCur;
		private Bitmap _bitmapOriginal;
		private long _docNumAsked;
		private List<EhrMeasureEvent> _listEhrMeasureEvents;
		private List<MedicationPat> _listMedicationPats;

		public FormMedicationReconcile() {
			InitializeComponent();
			InitializeLayoutManager();
			Lan.F(this);
		}

		private void FormMedicationReconcile_Load(object sender,EventArgs e) {
			FillMeds();
			FillReconcilesGrid();
		}

		private void FillMeds() {
			Medications.RefreshCache();
			_listMedicationPats=MedicationPats.Refresh(PatientCur.PatNum,checkDiscontinued.Checked);
			gridMeds.BeginUpdate();
			gridMeds.Columns.Clear();
			GridColumn col=new GridColumn(Lan.g("TableMedications","Medication"),140);
			gridMeds.Columns.Add(col);
			col=new GridColumn(Lan.g("TableMedications","Notes for Patient"),207);
			gridMeds.Columns.Add(col);
			col=new GridColumn(Lan.g("TableMedications","Disc"),28,HorizontalAlignment.Center);//discontinued
			gridMeds.Columns.Add(col);
			gridMeds.ListGridRows.Clear();
			GridRow row;
			for(int i=0;i<_listMedicationPats.Count;i++) {
				row=new GridRow();
				if(_listMedicationPats[i].MedicationNum==0) {
					row.Cells.Add(_listMedicationPats[i].MedDescript);
				}
				else {
					Medication medicationGeneric=Medications.GetGenericOrDeleted(_listMedicationPats[i].MedicationNum);
					string medName=Medications.GetMedicationOrDeleted(_listMedicationPats[i].MedicationNum).MedName;
					if(medicationGeneric.MedicationNum!=_listMedicationPats[i].MedicationNum) {//not generic
						medName+=" ("+medicationGeneric.MedName+")";
					}
					row.Cells.Add(medName);
				}
				row.Cells.Add(_listMedicationPats[i].PatNote);
				if(MedicationPats.IsMedActive(_listMedicationPats[i])) {
					row.Cells.Add("");
				}
				else {//discontinued
					row.Cells.Add("X");
				}
				gridMeds.ListGridRows.Add(row);
			}
			gridMeds.EndUpdate();
		}

		private void resizePictBox() {
			if(pictBox.BackgroundImage!=null) {
				pictBox.BackgroundImage.Dispose();
			}
			if(_bitmapOriginal is null){
				return;
			}
			int width;
			int height;
			float ratio;
			//Resize the image at the width of the pictBox, then only resize to the height if it doesn't fit.
			width=pictBox.Width-4;
			ratio=(float)width/_bitmapOriginal.Width;
			height=(int)(_bitmapOriginal.Height*ratio);
			if(height>pictBox.Height) {
				height=pictBox.Height-4;
				ratio=(float)height/_bitmapOriginal.Height;
				width=(int)(_bitmapOriginal.Width*ratio);
			}
			Bitmap bitmapNew=new Bitmap(width,height);
			using Graphics g=Graphics.FromImage(bitmapNew);
			g.DrawImage(_bitmapOriginal,0,0,width,height);
			pictBox.BackgroundImage?.Dispose();
			pictBox.BackgroundImage=bitmapNew;
		}

		private void FormMedicationReconcile_ResizeEnd(object sender,EventArgs e) {
			resizePictBox();
		}

		private void checkDiscontinued_MouseUp(object sender,MouseEventArgs e) {
			FillMeds();
		}

		private void checkDiscontinued_KeyUp(object sender,KeyEventArgs e) {
			FillMeds();
		}

		private void FillReconcilesGrid() {
			gridReconcileEvents.BeginUpdate();
			gridReconcileEvents.Columns.Clear();
			GridColumn col=new GridColumn("DateTime",130);
			gridReconcileEvents.Columns.Add(col);
			col=new GridColumn("Details",600);
			gridReconcileEvents.Columns.Add(col);
			_listEhrMeasureEvents=EhrMeasureEvents.RefreshByType(PatientCur.PatNum,EhrMeasureEventType.MedicationReconcile);
			gridReconcileEvents.ListGridRows.Clear();
			GridRow row;
			for(int i=0;i<_listEhrMeasureEvents.Count;i++) {
				row=new GridRow();
				row.Cells.Add(_listEhrMeasureEvents[i].DateTEvent.ToString());
				row.Cells.Add(_listEhrMeasureEvents[i].EventType.ToString());
				gridReconcileEvents.ListGridRows.Add(row);
			}
			gridReconcileEvents.EndUpdate();
		}


		private void gridMeds_CellDoubleClick(object sender,ODGridClickEventArgs e) {
			using FormMedPat formMedPat=new FormMedPat();
			formMedPat.MedicationPatCur=_listMedicationPats[e.Row];
			formMedPat.ShowDialog();
			FillMeds();
		}

		private void FormMedicationReconcile_Resize(object sender,EventArgs e) {
			resizePictBox();
		}

		private void butPickRxListImage_Click(object sender,EventArgs e) {	
			if(PrefC.AtoZfolderUsed==DataStorageType.InDatabase && !ImageFiles.IsOn) {
				MsgBox.Show(this,"This option is not supported with images stored in the database.");
				return;
			}
			using FormImageSelect formImageSelect=new FormImageSelect();
			formImageSelect.PatNum=PatientCur.PatNum;
			formImageSelect.ShowDialog();
			if(formImageSelect.DialogResult!=DialogResult.OK) {
				return;
			}		
			if(ImageFiles.IsOn) {
				ShowListImageRouted(formImageSelect.SelectedDocNum);
				return;
			}
			ShowListImage(Documents.GetByNum(formImageSelect.SelectedDocNum));
		}

		///<summary>READS-IMAGES: the picture comes with the answer; the one before stays until then.</summary>
		private async void ShowListImageRouted(long docNum) {
			long patNum=PatientCur.PatNum;
			_docNumAsked=docNum;
			(Tuple<Document,Bitmap> read,string textFailed)=await ImageSaveL.TryReadAsync(() => {
				using IDisposable access=ImageAccess.Use(new ImageAccess(ImageChosenFor.Medications,patNum));
				Document documentRead=ImageRecords.GetDocument(docNum,patNum);
				bool isPicture=documentRead!=null && ImageStore.HasImageExtension(documentRead.FileName);
				return Tuple.Create(documentRead,isPicture ? ImageFiles.GetBitmapOfDocument(docNum,patNum,isWithDrawings:false) : null);
			});
			if(IsDisposed || _docNumAsked!=docNum) {
				read?.Item2?.Dispose();
				return;
			}
			if(read==null) {
				MsgBox.Show(Lan.g(this,"This image cannot be shown now.")+"\r\n"+textFailed);
				return;
			}
			if(read.Item1==null) {
				MsgBox.Show(this,"Document was previously deleted.");
				return;
			}
			if(!ImageStore.HasImageExtension(read.Item1.FileName)) {
				MsgBox.Show(this,"The selected file is not a supported image type.");
				return;
			}
			textDocDateDesc.Text=read.Item1.DateTStamp.ToShortDateString()+" - "+read.Item1.Description;
			_bitmapOriginal?.Dispose();
			_bitmapOriginal=read.Item2;
			resizePictBox();
		}

		private void ShowListImage(Document document) {
			string patFolder=ImageStore.GetPatientFolder(PatientCur,ImageStore.GetPreferredAtoZpath());
			if(!ImageStore.HasImageExtension(document.FileName)) {
				MsgBox.Show(this,"The selected file is not a supported image type.");
				return;
			}
			if(PrefC.AtoZfolderUsed!=DataStorageType.InDatabase && StoredFiles.TryGetPath(patFolder,document)==null) {
				MessageBox.Show(this,StoredFiles.TextNotUsed);
				return;
			}
			textDocDateDesc.Text=document.DateTStamp.ToShortDateString()+" - "+document.Description.ToString();
			_bitmapOriginal?.Dispose();
			if(PrefC.AtoZfolderUsed==DataStorageType.LocalAtoZ) {
				_bitmapOriginal=ImageStore.OpenImage(document,patFolder);
			}
			else {
				UI.ProgressWin progressWin=new UI.ProgressWin();
				progressWin.StartingMessage="Downloading Image...";
				byte[] byteArray=null;
				progressWin.ActionMain=() => {
					byteArray=CloudStorage.Download(patFolder,document.FileName);
				};
				progressWin.ShowDialog();
				if(byteArray==null || byteArray.Length==0){
					return;
				}
				using MemoryStream memoryStream=new MemoryStream(byteArray);
					_bitmapOriginal=new Bitmap(memoryStream);
			}
			//resizePictBox draws _bitmapOriginal: as the image looks in Images, turned and cropped.
			Bitmap bitmap=ImageHelper.ApplyDocumentSettingsToImage(document,_bitmapOriginal,ImageSettingFlags.ALL);
			_bitmapOriginal?.Dispose();
			_bitmapOriginal=bitmap;
			resizePictBox();
		}

		private void butAdd_Click(object sender,EventArgs e) {
			//select medication from list.  Additional meds can be added to the list from within that dlg
			using FormMedications formMedications=new FormMedications();
			formMedications.IsSelectionMode=true;
			formMedications.CanSelectHidden=false;//Hidden medications are not offered here.
			formMedications.ShowDialog();
			if(formMedications.DialogResult!=DialogResult.OK) {
				return;
			}
			MedicationPat medicationPat=new MedicationPat();
			medicationPat.PatNum=PatientCur.PatNum;
			medicationPat.MedicationNum=formMedications.SelectedMedicationNum;
			medicationPat.ProvNum=PatientCur.PriProv;
			using FormMedPat formMedPat=new FormMedPat();
			formMedPat.MedicationPatCur=medicationPat;
			formMedPat.IsNew=true;
			formMedPat.ShowDialog();
			if(formMedPat.DialogResult!=DialogResult.OK) {
				return;
			}
			FillMeds();
		}

		private void butAddEvent_Click(object sender,EventArgs e) {
			EhrMeasureEvent ehrMeasureEventNew = new EhrMeasureEvent();
			ehrMeasureEventNew.DateTEvent=DateTime.Now;
			ehrMeasureEventNew.EventType=EhrMeasureEventType.MedicationReconcile;
			ehrMeasureEventNew.PatNum=PatientCur.PatNum;
			ehrMeasureEventNew.MoreInfo="";
			ClinicalL.TrySave(() => EhrMeasureEvents.Insert(ehrMeasureEventNew));
			FillReconcilesGrid();
		}

		private void butDelete_Click(object sender,EventArgs e) {
			if(!Security.IsAuthorized(EnumPermType.EhrMeasureEventEdit)) {
				return;
			}
			if(gridReconcileEvents.SelectedIndices.Length<1) {
				MessageBox.Show("Please select at least one record to delete.");
				return;
			}
			for(int i=0;i<gridReconcileEvents.SelectedIndices.Length;i++) {
				if(!ClinicalL.TrySave(() => EhrMeasureEvents.Delete(_listEhrMeasureEvents[gridReconcileEvents.SelectedIndices[i]]))) {
					break;
				}
			}
			FillReconcilesGrid();
		}

	}
}