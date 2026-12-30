using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Data;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using OpenPmsDental.UI;
using CodeBase;
using OpenPmsDentalBusiness.Api.ImagesArea;

namespace OpenPmsDental {
	public partial class DashPatPicture:ODPictureBox,IDashWidgetField {
		private Bitmap _patPicture;
		private Document _docPatPicture;
		public LayoutManagerForms LayoutManager;

		public DashPatPicture() {
			InitializeComponent();
		}

		///<summary>UI-4c-2: the patient dashboard is office content (docs/specs/ui-refresh-plan.md, section 5.1), so the picture widget keeps today's
		///border, hint and padding wherever it sits.</summary>
		protected override bool IsContentLook {
			get {
				return true;
			}
		}

		public void PassLayoutManager(LayoutManagerForms layoutManager){
			LayoutManager=layoutManager;
		}

		public void SetData(PatientDashboardDataEventArgs data,SheetField sheetField) {
			if(!IsNecessaryDataAvailable(data)) {
				return;
			}
			if(_docPatPicture==null) {
				return;
			}
			Document docForPat=data.ListDocuments.FirstOrDefault(x => x.DocNum==_docPatPicture.DocNum);
			if(sheetField!=null && docForPat!=null) {
				_docPatPicture=docForPat;
				using(Bitmap bitmapCopy=new Bitmap(data.BitmapImagesModule)) {
					SwapPatPicture(() => {
						using(Bitmap bitmap=ImageHelper.ApplyDocumentSettingsToImage(_docPatPicture,bitmapCopy,ImageSettingFlags.ALL)) {
							return ImageHelper.GetBitmapSquare(bitmap,Math.Min(sheetField.Width,sheetField.Height));
						}
					});
				}
			}
		}

		private bool IsNecessaryDataAvailable(PatientDashboardDataEventArgs data) {
			if(data.Pat==null || data.ListDocuments==null || data.BitmapImagesModule==null) { 
				return false;//Necessary data not found in PatientDashboardDataEventArgs.  Make no change.
			}
			return true;
		}

		public void RefreshData(DashboardFacts dashboardFacts,SheetField sheetField) {
			Patient pat=dashboardFacts.Patient;
			if(pat==null || 
				PrefC.AtoZfolderUsed==DataStorageType.InDatabase)//Do not use patient image when A to Z folders are disabled.
			{
				Clear();
				return;
			}
			if(dashboardFacts.DictTexts!=null) {
				ShowThroughApi(dashboardFacts,sheetField);
				return;
			}
			try{
				_docPatPicture=DashboardFacts.GetPicture(sheetField.FieldValue);
				if(_docPatPicture is null) {
					Clear();
					return;
				}
				//GetFullImage applies cropping/transposing/etc...
				Bitmap fullImage=ImageHelper.GetImageCropped(_docPatPicture,ImageStore.GetPatientFolder(pat,ImageStore.GetPreferredAtoZpath()));
				SwapPatPicture(() => ImageHelper.GetBitmapSquare(fullImage,Math.Min(sheetField.Width,sheetField.Height)));
				fullImage.Dispose();
			}
			catch(Exception e){
				e.DoNothing();//Something went wrong retrieving the image.  Default to "Patient Picture Unavailable".
				Clear();
			}
		}

		///<summary>With the right to the layout. The adjustments of a DICOM image (noise reduction, sharpening) are not in the answer: it is shown without them.</summary>
		private void ShowThroughApi(DashboardFacts dashboardFacts,SheetField sheetField) {
			_docPatPicture=dashboardFacts.DictPictures.GetValueOrDefault(sheetField.SheetFieldDefNum);
			if(_docPatPicture==null) {
				Clear();
				return;
			}
			try {
				using IDisposable access=ImageAccess.Use(dashboardFacts.PictureAccess);
				using Bitmap bitmapRaw=ImageHelper.LoadBitmap(_docPatPicture,"",null);
				if(bitmapRaw==null) {
					Clear();
					return;
				}
				ImageHelper.ConvertCropIfNeeded(_docPatPicture,bitmapRaw,doSave:false);
				using Bitmap bitmap=ImageHelper.ApplyDocumentSettingsToImage(_docPatPicture,bitmapRaw,ImageSettingFlags.CROP|ImageSettingFlags.FLIP|ImageSettingFlags.ROTATE,(ImageAdjustSettings)null);//no colours, as before
				SwapPatPicture(() => ImageHelper.GetBitmapSquare(bitmap,Math.Min(sheetField.Width,sheetField.Height)));
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {//"Patient Picture Unavailable"
				Logger.LogToPath("The dashboard's picture of document "+_docPatPicture.DocNum+" could not be read: "+ex.GetType().Name,LogPath.Threads,LogPhase.Unspecified);
				Clear();
			}
		}

		public void RefreshView() {
			Image=_patPicture;
			HasBorder=true;
			TextNullImage="Patient Picture Unavailable";
		}

		private void SwapPatPicture(Func<Bitmap> funcGet) {
			Image imgOld=_patPicture;
			_patPicture=funcGet();
			imgOld?.Dispose();
			imgOld=null;
		}

		private void Clear() {
			_patPicture?.Dispose();
			_patPicture=null;
		}

	}
}
