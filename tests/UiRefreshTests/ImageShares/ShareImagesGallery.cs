// The gallery G-SHARE-IMAGES (docs/specs/share-images.md): the windows Before and After and Share with Patient in their states, the window of an image category without "(L) Show in Patient Portal", and the list of
// images with an ordinary folder for such a category; at 100% and 150%. OPMS_SHAREIMAGES_GALLERY names the folder. Made-up drawings and names only; nothing is shown, no database, no server.
// The two before pictures are made from the windows of today: the box, and the icon, are put back where they were.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using CodeBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.ImageShares;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using UiRefreshTests.Scan;

namespace UiRefreshTests.ImageShares {
	[TestClass]
	public class ShareImagesGallery {
		public const string VARIABLE_FOLDER="OPMS_SHAREIMAGES_GALLERY";
		private const BindingFlags FLAGS=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;

		private static T Get<T>(object target,string name) {
			return (T)target.GetType().GetField(name,FLAGS)!.GetValue(target)!;
		}

		///<summary>The window laid out at the scale, drawn without showing it.</summary>
		private static void Save(string folder,string name,float scale,FormODBase form,Action? actionFill) {
			using(form) {
				BuiltWindow builtWindow=WindowBuilder.LoadWithoutShow(form,WindowBuilder.GetLayoutManager(form));
				if(scale!=1f) {
					builtWindow.LayOutAt(scale);
				}
				FitGallery.SettleAfterHandles(builtWindow);
				actionFill?.Invoke();
				if(scale!=1f) {
					GridStyleGallery.ScaleFontsAsWindowsDoes(form.PanelClient,scale);
					ScaleOwnTexts(form.PanelClient,scale);
					//Laid out anew with the fonts that LayoutManager gives, which are without the screen's enlargement: they get their size again, as from Windows.
					List<(Control control,Font font)> listFonts=DesignSheetWindows.GetAll<Control>(form.PanelClient).Select(x => (x,x.Font)).ToList();
					(form as FormBeforeAndAfter)?.PlaceColumn();
					foreach((Control control,Font font) in listFonts.Where(x => x.control.Font.Size<x.font.Size-0.01f)) {
						control.Font=font;
					}
				}
				foreach(Control control in DesignSheetWindows.GetAll<Control>(form.PanelClient).Where(x => x.Parent is Panel && x.Parent.Name=="panelItems" && x.Top>=x.Parent.Height)) {
					control.Visible=false;//scrolled out of sight; the picture is made control by control and would show them
				}
				using Bitmap bitmap=DesignSheetWindows.DrawAtDpi(scale,() => DesignSheetWindows.Capture(form.PanelClient,Rectangle.Empty));
				bitmap.Save(Path.Combine(folder,name+"-"+(int)(scale*100)+".png"),ImageFormat.Png);
			}
		}

		///<summary>The two controls that write their own texts: on a screen Windows enlarges their font as every other.</summary>
		private static void ScaleOwnTexts(Control root,float scale) {
			foreach(Control control in DesignSheetWindows.GetAll<Control>(root).Where(x => x is ControlViews || x is ControlBeforeAfter)) {
				control.Font=new Font(control.Font.FontFamily,UiTheme.FontBody.Size*scale,UiTheme.FontBody.Unit);
			}
		}

		private static void SaveBeforeAfter(string folder,string name,float scale,BeforeAfterData beforeAfterData,ShareRights shareRights,Action<BeforeAfterModel,FormBeforeAndAfter>? actionState=null,bool hasPictures=true) {
			FakeImageSharing fakeImageSharing=new FakeImageSharing { HasPictures=hasPictures };
			BeforeAfterModel beforeAfterModel=new BeforeAfterModel(beforeAfterData,shareRights,fakeImageSharing);
			FormBeforeAndAfter form=new FormBeforeAndAfter(beforeAfterModel,fakeImageSharing);
			Save(folder,name,scale,form,() => {
				form.FillAll();
				actionState?.Invoke(beforeAfterModel,form);
				form.FillAll();
			});
		}

		private static void OpenAdjust(FormBeforeAndAfter form) {
			form.GetType().GetField("_isAdjusting",FLAGS)!.SetValue(form,true);
		}

		[TestMethod]
		public void Gallery_ShareImages() {
			string folder=Environment.GetEnvironmentVariable(VARIABLE_FOLDER)??"";
			if(folder=="") {
				Assert.Inconclusive("Opt-in: "+VARIABLE_FOLDER+" names the folder.");
			}
			Directory.CreateDirectory(folder);
			BeforeAfterData dataOne=FakeImageSharing.MakeData(FakeImageSharing.MakeComparison());
			BeforeAfterData dataUnsure=FakeImageSharing.MakeData(FakeImageSharing.MakeComparison(isSure:false));
			BeforeAfterData dataSet=FakeImageSharing.MakeData(FakeImageSharing.MakeComparison(41,setNum:7,title:"Your front teeth").With(x => x.View="Front"),FakeImageSharing.MakeComparison(42,setNum:7,title:"Your front teeth",docNumBefore:68).With(x => x.View="Left side"),
				FakeImageSharing.MakeComparison(43,setNum:7,title:"Your front teeth",docNumBefore:78).With(x => x.View="Right side"));
			BeforeAfterData dataChild=new BeforeAfterData(new SharePatient(913,"Theo Demo",9),new[] {
				new PortalReader(913,"Theo Demo",false,NoticeWay.None),new PortalReader(912,"Ines Demo",true,NoticeWay.None,"the practice has not turned on this message.") },dataOne.Comparisons,dataOne.Shares);
			StaRunner.Run(() => {
				NoDatabaseGuard.Install();
				Thread.CurrentThread.CurrentCulture=new System.Globalization.CultureInfo("en-US",false);
				foreach(float scale in new[] { 1f,1.5f }) {
					SaveBeforeAfter(folder,"1-opened",scale,dataOne,FakeImageSharing.AllRights);
					SaveBeforeAfter(folder,"2-not-sure",scale,dataUnsure,FakeImageSharing.AllRights);
					SaveBeforeAfter(folder,"3-match-two-points",scale,dataUnsure,FakeImageSharing.AllRights,(model,form) => {
						model.StartMarking();
						model.MarkAsync(BeforeAfterSide.Before,0.32,0.52,CancellationToken.None).Wait();
						model.MarkAsync(BeforeAfterSide.After,0.37,0.45,CancellationToken.None).Wait();
						model.MarkAsync(BeforeAfterSide.Before,0.68,0.52,CancellationToken.None).Wait();
					});
					SaveBeforeAfter(folder,"4-adjust",scale,dataOne,FakeImageSharing.AllRights,(model,form) => {
						OpenAdjust(form);
						model.SetMoving(MovingPart.Both);
						model.SetCaption("The crown matches the teeth beside it.");
						model.Turn(0.1);
					});
					SaveBeforeAfter(folder,"5-adjust-beside",scale,dataSet,FakeImageSharing.AllRights,(model,form) => {
						OpenAdjust(form);
						Get<OpenPmsDental.UI.CheckBox>(form,"checkBeside").Checked=true;
					});
					SaveBeforeAfter(folder,"6-shared",scale,dataSet,FakeImageSharing.AllRights,(model,form) => model.PressMainAsync(true,CancellationToken.None).Wait());
					SaveBeforeAfter(folder,"7-child-no-notice",scale,dataChild,FakeImageSharing.AllRights);
					SaveBeforeAfter(folder,"8-may-not-share",scale,dataOne,new ShareRights(false,false,true));
					SaveBeforeAfter(folder,"9-no-answer",scale,dataOne,FakeImageSharing.AllRights,hasPictures:false);
					SaveReady(folder,"15-ready-set",scale,dataSet);
					SaveReady(folder,"16-ready-and-to-look-at",scale,new BeforeAfterData(dataOne.Patient,dataOne.Readers,dataOne.Comparisons.Concat(new[] { FakeImageSharing.MakeComparison(51,isSure:false,title:"Your lower teeth") }).ToList(),dataOne.Shares));
					SaveReady(folder,"17-only-to-look-at",scale,dataUnsure);
					SaveShare(folder,"10-share-one",scale,new[] { new ImageToShare(61,0,"12/15/2026 Smile") });
					SaveShare(folder,"11-share-four",scale,new[] { new ImageToShare(61,0,"12/15/2026 Smile"),new ImageToShare(62,0,"12/15/2026 Bitewing, left"),new ImageToShare(0,5,"12/15/2026 4 bitewings (mount)") { HasDrawings=true },
						new ImageToShare(63,0,"12/15/2026 Bitewing, right") });
					SaveCamera(folder,scale,isHeld:false);
					SaveCamera(folder,scale,isHeld:true);
					SaveBubble(folder,scale);
					SaveChartMenu(folder,scale);
					SaveCategory(folder,scale,isBefore:true);
					SaveCategory(folder,scale,isBefore:false);
				}
			});
			bool isWpfDrawn=true;
			IconRendererTests.RunSta(() => {
				isWpfDrawn=ControlPictures.RendersWpf();
				foreach(float scale in isWpfDrawn ? new[] { 1f,1.5f } : Array.Empty<float>()) {
					SaveToolBar(folder,scale,isBefore:true);
					SaveToolBar(folder,scale,isBefore:false);
					SaveList(folder,scale,isBefore:true);
					SaveList(folder,scale,isBefore:false);
					SaveList(folder,scale,isBefore:false,hasShares:true);
				}
			});
			if(!isWpfDrawn) {
				Assert.Inconclusive("The pictures of the toolbar (21-) and of the list (13-, 19-) were not written: WPF draws nothing in this session (a disconnected or locked desktop).");
			}
		}

		private static void SaveReady(string folder,string name,float scale,BeforeAfterData beforeAfterData) {
			int Scale(int val) => (int)Math.Round(val*scale);
			using ControlReady controlReady=new ControlReady(new FakeImageSharing(),Scale) { Width=Scale(1000) };
			LayoutManagerForms layoutManager=new LayoutManagerForms();
			layoutManager.SetScaleMS(scale);
			controlReady.SetLayoutManager(layoutManager);
			if(scale!=1f) {
				GridStyleGallery.ScaleFontsAsWindowsDoes(controlReady,scale);
				ScaleOwnTexts(controlReady,scale);
			}
			controlReady.SetData(beforeAfterData,FakeImageSharing.AllRights);
			controlReady.Height=controlReady.GetHeightNeeded(controlReady.Width);
			controlReady.PerformLayout();
			using Bitmap bitmap=DesignSheetWindows.DrawAtDpi(scale,() => DesignSheetWindows.Capture(controlReady,Rectangle.Empty));
			bitmap.Save(Path.Combine(folder,name+"-"+(int)(scale*100)+".png"),ImageFormat.Png);
		}

		private static void SaveShare(string folder,string name,float scale,ImageToShare[] arrayImagesToShare) {
			FakeImageSharing fakeImageSharing=new FakeImageSharing();
			BeforeAfterData data=FakeImageSharing.MakeData(FakeImageSharing.MakeComparison());
			FormShareWithPatient form=new FormShareWithPatient(new SharePatientModel(data.Patient,data.Readers,arrayImagesToShare,fakeImageSharing),fakeImageSharing);
			Save(folder,name,scale,form,form.LoadPictures);
		}

		///<summary>The live picture is a little off; the earlier one lies faintly over it.</summary>
		private static void SaveCamera(string folder,float scale,bool isHeld) {
			CameraSessionGallery.GalleryStore galleryStore=new CameraSessionGallery.GalleryStore { PhotoMountState=new ImagingCapture.Photo.PhotoMountState {
				Mount=new Mount { MountNum=1,Description="Intraoral photos",Width=900,Height=600 },
				ListSlots=Enumerable.Range(0,3).Select(x => new ImagingCapture.Photo.PhotoSlot { MountItemNum=11+x,ItemOrder=x+1,Xpos=x*300,Width=300,Height=300,GuideLabel=new[] { "Front","Right","Left" }[x],SlotKind=MountSlotKind.Intraoral }).ToList() } };
			int Scale(int val) => (int)Math.Round(val*scale);
			using ControlCameraSession controlCameraSession=new ControlCameraSession(galleryStore,Scale) { Size=new Size(Scale(1100),Scale(640)),FuncDisplayTeeth=x => x,EarlierPhotos=new OneEarlierPhoto() };
			if(scale!=1f) {
				GridStyleGallery.ScaleFontsAsWindowsDoes(controlCameraSession,scale);
			}
			LayoutManagerForms layoutManager=new LayoutManagerForms();
			layoutManager.SetScaleMS(scale);
			controlCameraSession.SetLayoutManager(layoutManager);
			Assert.AreEqual("",controlCameraSession.Start(new Patient { PatNum=912,LName="Demo",FName="Ines",Preferred="",MiddleI="" },galleryStore.PhotoMountState.Mount,5));
			controlCameraSession.GetType().GetMethod("ShowStatus",FLAGS)!.Invoke(controlCameraSession,new object[] { ImagingCapture.Video.VideoStatusText.Streaming() });
			Bitmap bitmapLive=new Bitmap(1280,960);
			using(Graphics g=Graphics.FromImage(bitmapLive)) {
				using Bitmap bitmapSmile=FakeImageSharing.DrawSmile(true);
				g.DrawImage(bitmapSmile,new Rectangle(0,0,1280,960));
			}
			Get<PictureBox>(controlCameraSession,"pictureLive").Image=bitmapLive;
			Get<Label>(controlCameraSession,"labelCamera").Text="Camera: USB intraoral camera";
			string folderHeld=Path.Combine(Path.GetTempPath(),"held-photo-"+Guid.NewGuid().ToString("N"));
			if(isHeld) {
				Directory.CreateDirectory(folderHeld);
				controlCameraSession.FolderHeld=folderHeld;
				using Bitmap bitmapTaken=new Bitmap(bitmapLive);
				controlCameraSession.GetType().GetMethod("Hold",FLAGS)!.Invoke(controlCameraSession,new object[] { bitmapTaken,controlCameraSession.Model.PlanShot() });
				Get<Control>(controlCameraSession,"panelFlash").Visible=false;//for a moment only
			}
			controlCameraSession.PerformLayout();
			using Bitmap bitmap=DesignSheetWindows.DrawAtDpi(scale,() => DesignSheetWindows.Capture(controlCameraSession,Rectangle.Empty));
			if(isHeld) {
				controlCameraSession.GetType().GetMethod("EndHeld",FLAGS)!.Invoke(controlCameraSession,new object[] { true });
				Directory.Delete(folderHeld,true);
			}
			bitmap.Save(Path.Combine(folder,(isHeld ? "18-camera-again-next-" : "14-camera-earlier-photo-")+(int)(scale*100)+".png"),ImageFormat.Png);
		}

		private sealed class OneEarlierPhoto:IEarlierPhotos {
			public System.Threading.Tasks.Task<EarlierPhoto?> GetAsync(ImagingCapture.Photo.PhotoSlot? photoSlot,CancellationToken cancellationToken) {
				return System.Threading.Tasks.Task.FromResult<EarlierPhoto?>(new EarlierPhoto(FakeImageSharing.DrawSmile(false),58,new DateTime(2026,11,3)));
			}
		}

		private static void SaveCategory(string folder,float scale,bool isBefore) {
			FormDefEditImages form=new FormDefEditImages(new Def { ItemName="Example photos",ItemValue="XL",Category=DefCat.ImageCats });
			if(isBefore) {
				OpenPmsDental.UI.GroupBox groupBox=Get<OpenPmsDental.UI.GroupBox>(form,"groupBox1");
				form.ClientSize=new Size(form.ClientSize.Width,form.ClientSize.Height+24);
				groupBox.Height=363;
				foreach(Control control in groupBox.Controls.Cast<Control>().Where(x => x.Top>=95).ToList()) {
					control.Top+=24;
				}
				Get<Control>(form,"checkClaimAttachShow").Top+=24;
				groupBox.Controls.Add(new OpenPmsDental.UI.CheckBox { Text="(L) Show in Patient Portal",Location=new Point(8,95),Size=new Size(159,20),Checked=true });
				form.GetType().GetMethod("InitializeLayoutManager",FLAGS)!.Invoke(form,new object[] { false,false });
			}
			Save(folder,isBefore ? "12-category-before" : "12-category-after",scale,form,() => Get<OpenPmsDental.UI.CheckBox>(form,"checkChartModule").Checked=true);
		}

		///<summary>Imaging's toolbar in a window 1920 and 1280 wide, with the buttons that the program's source adds; what has no room is in the button at its right end, as before.</summary>
		private static void SaveToolBar(string folder,float scale,bool isBefore) {
			Toolbars.ToolBarSource toolBarSource=Toolbars.ToolBarSources.ReadAll().Single(x => x.Id=="imaging");
			int idx=toolBarSource.ListButtons.FindIndex(x => x.Text=="Before and After");
			Assert.AreEqual("Share with Patient...",toolBarSource.ListButtons[idx+1].Text);
			if(isBefore) {
				toolBarSource.ListButtons.RemoveRange(idx-1,3);//with the line before them
			}
			foreach(int widthWindow in new[] { 1920,1280 }) {
				int width=Toolbars.ToolBarSources.GetModuleWidth(widthWindow);
				WpfControls.UI.ToolBar toolBar=Toolbars.ToolBarModel.BuildToolBarWpf(toolBarSource,withMenus:true);
				using Bitmap bitmap=ControlPictures.RenderWpf(toolBar,width,Toolbars.ToolBarModel.HEIGHT_TOOLBAR,scale);
				bitmap.Save(Path.Combine(folder,"21-toolbar-"+widthWindow+(isBefore ? "-before-" : "-after-")+(int)(scale*100)+".png"),ImageFormat.Png);
			}
		}

		///<summary>The Chart's menu of one completed procedure, with the items that a practice outside Canada has there: before, and with the new item at its end as the program words it in each case.</summary>
		private static void SaveChartMenu(string folder,float scale) {
			using Form form=new Form { StartPosition=FormStartPosition.Manual,Location=new Point(-4000,-4000),ShowInTaskbar=false };
			form.Show();
			using ControlChart controlChart=new ControlChart();
			using ContextMenuStrip contextMenuStrip=new ContextMenuStrip();//the Chart's own asks for the rows that are selected
			foreach(string nameItem in new[] { "menuItemDelete","menuItemEditSelected","menuItemGroupSelected","menuItemPrintProg" }) {
				contextMenuStrip.Items.Add(Get<ToolStripMenuItem>(controlChart,nameItem));
			}
			using Font font=new Font(UiTheme.FontBody.FontFamily,UiTheme.FontBody.Size*scale,UiTheme.FontBody.Unit==GraphicsUnit.Pixel ? GraphicsUnit.Pixel : GraphicsUnit.Point);
			contextMenuStrip.Font=font;
			void Save(string name) {
				contextMenuStrip.Show(form,Point.Empty);
				Application.DoEvents();
				using(Bitmap bitmap=new Bitmap(contextMenuStrip.Width,contextMenuStrip.Height)) {
					contextMenuStrip.DrawToBitmap(bitmap,new Rectangle(Point.Empty,bitmap.Size));
					bitmap.Save(Path.Combine(folder,"22-chart-menu-"+name+"-"+(int)(scale*100)+".png"),ImageFormat.Png);
				}
				contextMenuStrip.Close();
			}
			Save("before");
			ToolStripMenuItem menuItem=new ToolStripMenuItem();
			contextMenuStrip.Items.Add(menuItem);
			foreach((string name,OpenPmsDentalBusiness.Api.ChartModuleBeforeAndAfterItem item) in new[] {
				("after-ready",new OpenPmsDentalBusiness.Api.ChartModuleBeforeAndAfterItem { ComparisonNums=new List<long> { 41 },State="Ready" }),
				("after-none",new OpenPmsDentalBusiness.Api.ChartModuleBeforeAndAfterItem { Missing="After" }) })
			{
				menuItem.Text=ShareTexts.GetChartMenu(item);
				menuItem.Enabled=item.ComparisonNums.Count>0;
				Save(name);
			}
		}

		///<summary>The appointment's bubble, its line only, drawn by the panel's own method.</summary>
		private static void SaveBubble(string folder,float scale) {
			using OpenPmsDental.UI.ControlApptPanel controlApptPanel=new OpenPmsDental.UI.ControlApptPanel { FuncGetCountReadyComparisons=x => 1 };
			using Font font=new Font(FontFamily.GenericSansSerif,8f*scale);
			using DataTable table=new DataTable();
			table.Columns.Add("PatNum");
			DataRow dataRow=table.Rows.Add("912");
			int width=(int)(240*scale);
			using Bitmap bitmap=new Bitmap(width,(int)(44*scale));
			using(Graphics g=Graphics.FromImage(bitmap)) {
				g.Clear(UiTheme.GetColor(EnumUiColor.SurfaceRaised));
				g.DrawRectangle(Pens.Gray,0,0,bitmap.Width-1,bitmap.Height-1);
				g.DrawString("Demo, Ines",font,Brushes.Black,new PointF(4*scale,4*scale));
				typeof(OpenPmsDental.UI.ControlApptPanel).GetMethod("DrawBubbleReadyComparisons",FLAGS)!.Invoke(controlApptPanel,new object[] { g,font,dataRow,4f*scale,20f*scale,width });
			}
			bitmap.Save(Path.Combine(folder,"20-bubble-"+(int)(scale*100)+".png"),ImageFormat.Png);
		}

		private static void SaveList(string folder,float scale,bool isBefore,bool hasShares=false) {
			int height=hasShares ? 210 : 150;
			WpfControls.UI.ImageSelector imageSelector=new WpfControls.UI.ImageSelector { Width=260,Height=height };
			if(hasShares) {
				int count=0;
				imageSelector.FuncGetMark=(nodeType,num) => new[] { "Seen","","Shared" }[count++%3];
				imageSelector.SetAbove("Before and After",new List<(long,string,string)> { (41,"Your front teeth","Shared"),(51,"Your lower teeth","To look at") });
			}
			imageSelector.SetCategories(new List<Def> { new Def { DefNum=1,ItemName="Radiographs",ItemValue="" },new Def { DefNum=2,ItemName="Example photos",ItemValue="L" } });
			DataTable table=(DataTable)typeof(ImageSelectorRowsTests).GetMethod("NewTable",BindingFlags.Static|BindingFlags.NonPublic)!.Invoke(null,new object[] { new[] { "Panoramic","Smile" } })!;
			imageSelector.SetData(null,table,false,"");
			if(isBefore) {
				System.Windows.Controls.StackPanel stackPanel=ListStateControls.GetPrivate<System.Windows.Controls.StackPanel>(imageSelector,"stackPanel");
				System.Windows.Controls.Border border=stackPanel.Children.OfType<System.Windows.Controls.Border>().First(x => Texts(x).Contains("Example photos"));
				System.Windows.Controls.Grid gridIcon=((System.Windows.Controls.Grid)border.Child).Children.OfType<System.Windows.Controls.Grid>().First(x => x.Width==16);
				gridIcon.Children.Clear();
				WpfControls.UI.IconLibrary.DrawWpf(WpfControls.UI.EnumIcons.ImageSelectorFolderWeb,gridIcon);
			}
			using Bitmap bitmap=ControlPictures.RenderWpf(imageSelector,260,height,scale);
			bitmap.Save(Path.Combine(folder,(hasShares ? "19-list-with-shares-" : isBefore ? "13-list-before-" : "13-list-after-")+(int)(scale*100)+".png"),ImageFormat.Png);
		}

		private static List<string> Texts(System.Windows.Controls.Border border) {
			return border.Child is System.Windows.Controls.Grid grid ? grid.Children.OfType<System.Windows.Controls.TextBlock>().Select(x => x.Text).ToList() : new List<string>();
		}
	}
}
