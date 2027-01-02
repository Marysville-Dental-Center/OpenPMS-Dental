// The Imaging module: sharing images with the patient, and before and afters (docs/specs/share-images.md, sections 4 to 6). All of it is there only while the server has the feature (ImageShareCalls.IsServed).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Threading;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDental.ImageShares;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.ImagesArea;

namespace OpenPmsDental {
	public partial class ControlImages {
		private ControlReady? _controlReady;
		private ApiImageSharing? _apiImageSharing;
		///<summary>Two images are being lined up: a second click waits for the first.</summary>
		private bool _isLiningUp;

		///<summary>With a save the list, the marks and what is ready come new.</summary>
		private ApiImageSharing GetImageSharing() {
			return _apiImageSharing??=new ApiImageSharing(() => _apiScreenImages?.Saved);
		}

		///<summary>What is known of the patient that is shown; null for nobody, or without the feature.</summary>
		private ImageSharesShown? GetSharesShown() {
			ImagesModuleData? imagesModuleData=_apiScreenImages?.Shown;
			return _patient==null || imagesModuleData==null || imagesModuleData.Question.PatNum!=_patient.PatNum ? null : ImageSharesShown.From(imagesModuleData);
		}

		#region Toolbar
		///<summary>After Paste, before Forms and the program links.</summary>
		private void AddShareButtons() {
			if(!ImageShareCalls.IsServed()) {
				return;
			}
			toolBarMain.AddSeparator();
			toolBarMain.Add(Lan.g(this,"Before and After"),(sender,e) => OpenBeforeAfterOfChosen(),toolTipText:Lan.g(this,"Lay two images over each other with a slider between them"));
			toolBarMain.Add(Lan.g(this,"Share with Patient..."),(sender,e) => ShareChosen(),toolTipText:Lan.g(this,"Show the selected images to the patient in the patient portal"));
		}

		///<summary>What is chosen: several in the list, one image, one in a mount, or the whole mount; without what is no picture, such as a PDF, and then isAllPictures is false.</summary>
		private List<ImageToShare> GetImagesChosen(out bool isAllPictures) {
			isAllPictures=true;
			List<ImageToShare> listImagesToShare=new List<ImageToShare>();
			List<NodeTypeAndKey> listNodeTypeAndKeys=imageSelector.GetSelectedMulti();
			ControlImageDisplay? controlImageDisplay=GetControlImageDisplaySelected();
			if(listNodeTypeAndKeys.Count<2 && controlImageDisplay!=null && controlImageDisplay.IsMountShowing() && controlImageDisplay.IsMountItemSelected()) {
				Document? document=controlImageDisplay.GetDocumentShowing(controlImageDisplay.GetIdxSelectedInMount());
				if(document!=null) {
					listImagesToShare.Add(new ImageToShare(document.DocNum,0,GetText(document.DateCreated.ToShortDateString(),document.Description)) { HasDrawings=controlImageDisplay.HasDrawingsOn(document.DocNum) });
					return listImagesToShare;
				}
			}
			foreach(NodeTypeAndKey nodeTypeAndKey in listNodeTypeAndKeys.Where(IsImage)) {
				DataRow? dataRow=imageSelector.GetRow(nodeTypeAndKey.NodeType,nodeTypeAndKey.PriKey);
				if(dataRow==null) {
					continue;
				}
				bool isMount=nodeTypeAndKey.NodeType==EnumImageNodeType.Mount;
				if(!isMount && !IsPicture(dataRow[ImagesTable.COLUMN_FILE_NAME].ToString()??"")) {
					isAllPictures=false;
					continue;
				}
				long docNum=isMount ? 0 : nodeTypeAndKey.PriKey;
				listImagesToShare.Add(new ImageToShare(docNum,isMount ? nodeTypeAndKey.PriKey : 0,GetText(PIn.Date(dataRow["DateCreated"].ToString()).ToShortDateString(),dataRow["description"].ToString()??"")) {
					HasDrawings=docNum!=0 ? controlImageDisplay?.HasDrawingsOn(docNum)==true : controlImageDisplay?.HasDrawingsInMount(nodeTypeAndKey.PriKey)==true });
			}
			return listImagesToShare;
		}

		private static string GetText(string date,string description) {
			return description=="" ? date : date+" "+description;
		}

		private static bool IsPicture(string fileName) {
			return ImageHelper.HasImageExtension(fileName) || ImageHelper.IsDicomPath(fileName);
		}

		private void ShareChosen() {
			ImageSharesShown? imageSharesShown=GetSharesShown();
			if(imageSharesShown==null) {
				return;
			}
			List<ImageToShare> listImagesToShare=GetImagesChosen(out bool isAllPictures);
			ShareRights shareRights=BeforeAfterL.GetRights();
			if(!shareRights.CanShare) {
				listImagesToShare.RemoveAll(x => !imageSharesShown.IsShared(x.DocNum,x.MountNum));
				if(!shareRights.CanStop || listImagesToShare.Count==0) {//who may not share may still end what is shared
					Security.IsAuthorized(EnumPermType.ImageShare);//says so
					return;
				}
			}
			if(listImagesToShare.Count==0) {
				MsgBox.Show(this,isAllPictures ? "Please select one or more images first." : "Only pictures can be shared: no PDFs, videos or other files.");
				return;
			}
			if(listImagesToShare.Count>SharePatientModel.ItemsMax) {
				MsgBox.Show(this,"Please select at most 100 images.");
				return;
			}
			if(!isAllPictures && !MsgBox.Show(this,MsgBoxButtons.OKCancel,"Only pictures can be shared. PDFs, videos and other files are left out. Continue?")) {
				return;
			}
			SharePatientModel sharePatientModel=new SharePatientModel(imageSharesShown.Data.Patient,imageSharesShown.Data.Readers,listImagesToShare,GetImageSharing(),imageSharesShown.Data.Shares,shareRights);
			using FormShareWithPatient formShareWithPatient=new FormShareWithPatient(sharePatientModel,GetImageSharing());
			formShareWithPatient.ShowDialog(this);
		}
		#endregion

		#region Before and after
		private void OpenBeforeAfterOfChosen() {
			ImageSharesShown? imageSharesShown=GetSharesShown();
			if(imageSharesShown==null || !BeforeAfterL.IsAuthorized()) {
				return;
			}
			List<long> listDocNums=GetImagesChosen(out bool _).Where(x => x.DocNum!=0).Select(x => x.DocNum).ToList();
			if(listDocNums.Count==1) {//one in a mount, where no second one can be chosen, or one in the list
				long docNumOther=PickOther(listDocNums[0]);
				if(docNumOther==0) {
					return;
				}
				listDocNums.Add(docNumOther);
			}
			if(listDocNums.Count!=2) {
				MsgBox.Show(this,"Please select the two images first: click one, and hold Ctrl for the other.");
				return;
			}
			Comparison? comparisonThere=imageSharesShown.Data.Comparisons.FirstOrDefault(x => listDocNums.Contains(x.Before.DocNum) && listDocNums.Contains(x.After.DocNum));
			if(comparisonThere!=null) {
				OpenComparison(comparisonThere.ComparisonNum);
				return;
			}
			LineUpAndOpen(imageSharesShown,listDocNums);
		}

		///<summary>0 when nobody chose another one.</summary>
		private long PickOther(long docNumFirst) {
			MsgBox.Show(this,"Please choose the other image for the before and after.");
			using FormImagePickerPatient formImagePickerPatient=new FormImagePickerPatient();
			formImagePickerPatient.PatientCur=_patient;
			return formImagePickerPatient.ShowDialog(this)!=DialogResult.OK || formImagePickerPatient.DocNumSelected==docNumFirst ? 0 : formImagePickerPatient.DocNumSelected;
		}

		private async void LineUpAndOpen(ImageSharesShown imageSharesShown,List<long> listDocNums) {
			if(_isLiningUp) {
				return;
			}
			_isLiningUp=true;
			Cursor=Cursors.AppStarting;
			try {
				Comparison comparison=await GetImageSharing().LineUpAsync(imageSharesShown.Data.Patient.PatNum,listDocNums[0],listDocNums[1],Array.Empty<MarkedPlace>(),CancellationToken.None);
				if(IsDisposed || _patient?.PatNum!=imageSharesShown.Data.Patient.PatNum) {
					return;//somebody else is shown by now
				}
				BeforeAfterL.Open(new BeforeAfterData(imageSharesShown.Data.Patient,imageSharesShown.Data.Readers,new[] { comparison },imageSharesShown.Data.Shares),0,GetImageSharing());
			}
			catch(Exception ex) {
				ShareLog.Write("Two images were not lined up",ex,listDocNums[0]);
				if(!IsDisposed) {
					MsgBox.Show(ex.Message);
				}
			}
			finally {
				_isLiningUp=false;
				if(!IsDisposed) {
					Cursor=Cursors.Default;
				}
			}
		}

		///<summary>With those that belong to it.</summary>
		private void OpenComparison(long comparisonNum) {
			ImageSharesShown? imageSharesShown=GetSharesShown();
			if(imageSharesShown==null || !BeforeAfterL.IsAuthorized(isToLook:true)) {
				return;
			}
			BeforeAfterData? beforeAfterData=BeforeAfterL.GetWithItsSet(imageSharesShown.Data,comparisonNum,out int idx);
			if(beforeAfterData!=null) {
				BeforeAfterL.Open(beforeAfterData,idx,GetImageSharing());
			}
		}
		#endregion

		#region Camera
		///<summary>The mount that was made last from a layout, and the layout: so its slots find their earlier photos.</summary>
		private long _mountNumOfLayout;
		private long _mountDefNumOfMount;

		private void RememberLayout(Mount mount,MountDef mountDef) {
			_mountNumOfLayout=mount.MountNum;
			_mountDefNumOfMount=mountDef.MountDefNum;
		}

		///<summary>The earlier photos of a session: of a mount, and of the views that are taken without one. Null without the feature.</summary>
		private IEarlierPhotos? GetEarlierPhotos(Mount? mount) {
			if(!ImageShareCalls.IsServed()) {
				return null;
			}
			long patNum=_patient.PatNum;
			//Of a mount that is continued the layout is not known: the slots' texts say it.
			long mountDefNum=mount!=null && mount.MountNum==_mountNumOfLayout ? _mountDefNumOfMount : 0;
			return new EarlierPhotosOfViews(x => System.Threading.Tasks.Task.Run(() => ImageShareCalls.ReadViews(patNum)),ApiImageSharing.GetEarlierPictureAsync,mountDefNum);
		}

		///<summary>Same views as last time: into a new mount of the same layout when they were taken into one, else one after the other without a mount.</summary>
		private async void menuCameraSameViews_Click(object sender,System.Windows.RoutedEventArgs e) {
			if(_patient==null || _patient.PatNum==0 || !Security.IsAuthorized(EnumPermType.ImageCreate)) {
				return;
			}
			long patNum=_patient.PatNum;
			Cursor=Cursors.AppStarting;
			try {
				IReadOnlyList<OpenPmsDentalBusiness.Api.ImageViewToTake> listViews=await System.Threading.Tasks.Task.Run(() => ImageShareCalls.ReadViews(patNum));
				if(IsDisposed || _patient?.PatNum!=patNum) {
					return;//somebody else is shown by now
				}
				if(listViews.Count==0) {
					MsgBox.Show(this,"There are no earlier photos to take again. Choose a photo mount for the first ones: the next time its views are found by themselves.");
					return;
				}
				long mountDefNum=listViews[0].MountDefNum??0;
				MountDef? mountDef=mountDefNum==0 ? null : new ImagingCapture.Photo.OdPhotoStore().GetPhotoMountDefs().Find(x => x.MountDefNum==mountDefNum);
				if(mountDef!=null) {
					StartCameraSession(mountDef);
					return;
				}
				List<ImagingCapture.Photo.PhotoSlot> listSlots=EarlierPhotosOfViews.ToSlots(listViews);
				long defNumCategory=GetCameraCategoryOrAsk();
				if(defNumCategory!=0 && listSlots.Count>0) {
					StartCameraSessionCore(null!,defNumCategory,listSlots);
				}
			}
			catch(Exception ex) {
				ShareLog.Write("The views to take again were not read",ex,patNum);
				if(!IsDisposed) {
					MsgBox.Show(ex.Message);
				}
			}
			finally {
				if(!IsDisposed) {
					Cursor=Cursors.Default;
				}
			}
		}
		#endregion

		#region What is shown
		///<summary>An answer for the patient, or nobody: the panel at the top and the finished ones above the list. Draws only, as ImagesDraw.</summary>
		private void DrawShares() {
			if(!ImageShareCalls.IsServed()) {
				return;
			}
			ImageSharesShown? imageSharesShown=GetSharesShown();
			imageSelector.SetAbove(Lan.g(this,"Before and After"),imageSharesShown?.GetAbove()??new List<(long,string,string)>());
			if(_controlReady==null) {
				if(imageSharesShown==null) {
					return;
				}
				_controlReady=new ControlReady(GetImageSharing(),x => LayoutManager.Scale(x)) { Visible=false };
				_controlReady.SetLayoutManager(LayoutManager);
				_controlReady.LookCloser+=(sender,e) => {
					if(GetSharesShown() is ImageSharesShown imageSharesShownNow) {
						BeforeAfterL.Open(new BeforeAfterData(imageSharesShownNow.Data.Patient,imageSharesShownNow.Data.Readers,e.Comparisons,imageSharesShownNow.Data.Shares),e.Idx,GetImageSharing());
					}
				};
				Controls.Add(_controlReady);
			}
			_controlReady.SetData(imageSharesShown?.Data,BeforeAfterL.GetRights());
			bool isShown=_controlReady.GetHeightNeeded(Width)>0;
			if(_controlReady.Visible!=isShown || isShown) {
				_controlReady.Visible=isShown;
				LayoutControls();
			}
		}

		///<summary>LayoutControls: under the toolbars. Returns how much lower everything else begins.</summary>
		private int LayoutReady(int yTop) {
			int height=_controlReady?.GetHeightNeeded(Width)??0;
			if(height==0) {
				return 0;
			}
			if(Height-yTop-height<LayoutManager.Scale(200)) {
				_controlReady!.Bounds=new System.Drawing.Rectangle(0,yTop,0,0);//in a module this low the images come first; the finished ones are above the list
				return 0;
			}
			_controlReady!.Bounds=new System.Drawing.Rectangle(0,yTop,Width,height);
			return height+LayoutManager.Scale(UiGrid.SIBLING_GAP);
		}

		///<summary>Before something is deleted or moved to another patient: when the patient sees it, or sees a mount or a before and after with it, that is said, and may be thought over.</summary>
		private bool MayEndSharing(IReadOnlyList<long> listDocNums,long mountNum) {
			return GetSharesShown()?.IsAnyShared(listDocNums,mountNum)!=true || MsgBox.Show(this,MsgBoxButtons.OKCancel,"This is shared with the patient, who then does not see it any more. Continue?");
		}
		#endregion
	}
}
