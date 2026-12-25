// The gallery G-PREDET-DOUBT (docs/port-notes/PREDET-4.md, In doubt): the Treatment Plan's Predet column for a preauthorization of which nobody knows whether it went, its hover text,
// and the warning of such a claim in Send Claims (UnconfirmedSends.GetWarning). The module and the window are opened on this run's scratch database and filled as they fill themselves;
// only what the API and the run would answer is set. Drawn with the code before the change, this file makes the before pictures: OPMS_PREDETDOUBT_GALLERY names the folder.
// Fictional data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using CodeBase;
using DataConnectionBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Workflow;
using OpenPmsDentalBusiness.Eclaims;
using UiRefreshTests.Scan;

namespace UiRefreshTests {
	[TestClass]
	public class PredetDoubtGallery {
		public const string VARIABLE_FOLDER="OPMS_PREDETDOUBT_GALLERY";
		private const BindingFlags FLAGS=BindingFlags.Instance|BindingFlags.Static|BindingFlags.NonPublic|BindingFlags.Public;

		private static void Set(object target,string name,object? value) {
			target.GetType().GetField(name,FLAGS)?.SetValue(target,value);//null: the code before the change
		}

		private static void SetAddress(ApiAddress? apiAddress) {
			typeof(ApiConnection).GetField("_apiAddress",FLAGS)!.SetValue(null,apiAddress);
			typeof(ApiConnection).GetField("_isAddressRead",FLAGS)!.SetValue(null,true);
		}

		///<summary>The module after its states were read and its run: the first planned procedure's preauthorization may have been sent, the second's was, the third waits.</summary>
		private static void FillPredet(ControlTreat controlTreat,long patNum,List<long> listProcNums) {
			PredetRead predetRead=new PredetRead { PatNum=patNum };
			string[] arrayStates={ PredetLogic.STATE_WAITING,PredetLogic.STATE_SENT,PredetLogic.STATE_WAITING };
			for(int i=0;i<listProcNums.Count && i<arrayStates.Length;i++) {
				predetRead.Items.Add(new WorkflowPredetermination { PatNum=patNum,ProcNum=listProcNums[i],State=arrayStates[i],Decision=PredetLogic.DECISION_YES,
					DateSent=arrayStates[i]==PredetLogic.STATE_SENT ? new DateOnly(2026,12,22) : (DateOnly?)null });
			}
			Set(controlTreat,"_predetRead",predetRead);
			Set(controlTreat,"_predetPatNumInDoubt",patNum);
			Set(controlTreat,"_hashSetPredetInDoubt",new HashSet<long> { listProcNums[0] });
			SetAddress(ApiAddress.Parse("api.example.com"));
			try {
				typeof(ControlTreat).GetMethod("PredetRefillKeepSelection",FLAGS)!.Invoke(controlTreat,null);
			}
			finally {
				SetAddress(null);
			}
		}

		///<summary>The window as on a screen of that scale: WindowBuilder's LayOutAt for a window that is already filled.</summary>
		private static void LayOutAt(FormODBase formODBase,float scale) {
			LayoutManagerForms layoutManager=formODBase.GetLayoutManager();
			layoutManager.SetScaleMS(scale);
			Size sizeClient=new Size(layoutManager.Scale(layoutManager.SizeClientOriginal.Width),layoutManager.Scale(layoutManager.SizeClientOriginal.Height));
			formODBase.Size=sizeClient+new Size(layoutManager.Scale(16),layoutManager.Scale(8)+layoutManager.GetHeightTitleBar());
			layoutManager.LayoutFormBoundsAndFonts(formODBase);
			formODBase.PanelClient.Size=sizeClient;//whole, also where the window is larger than this computer's screen
			layoutManager.LayoutControlBoundsAndFonts(formODBase.PanelClient);
			GridStyleGallery.ScaleFontsAsWindowsDoes(formODBase.PanelClient,scale);
		}

		///<summary>The cell and its hover text below it (Windows shows the tip only over a window on the screen).</summary>
		private static void DrawHover(string path,string cell,string toolTip,float scale) {
			using Font font=new Font(UiTheme.FontBody.FontFamily,UiTheme.FontBody.Size*scale,UiTheme.FontBody.Style);
			TextFormatFlags textFormatFlags=TextFormatFlags.WordBreak|TextFormatFlags.NoPrefix;
			Size sizeTip=TextRenderer.MeasureText(toolTip,font,new Size((int)(400*scale),0),textFormatFlags);
			int space=(int)Math.Round(8*scale);
			int heightCell=font.Height+space;
			Color colorSurface=UiTheme.GetColor(EnumUiColor.Surface);
			using Bitmap bitmap=new Bitmap(sizeTip.Width+space*5,heightCell+sizeTip.Height+space*4,PixelFormat.Format24bppRgb);
			using(Graphics g=Graphics.FromImage(bitmap)) {
				g.Clear(colorSurface);
				using Pen pen=new Pen(UiTheme.GetColor(EnumUiColor.StrokeStrong));
				g.DrawRectangle(pen,0,0,bitmap.Width-1,heightCell);
				TextRenderer.DrawText(g,cell,font,new Point(space/2,space/2),cell=="Sent?" ? UiTheme.Danger : UiTheme.Text,colorSurface);//a background, so that the letters are smooth
				Rectangle rectangleTip=new Rectangle(space*2,heightCell+space,sizeTip.Width+space,sizeTip.Height+space);
				g.DrawRectangle(pen,rectangleTip);
				TextRenderer.DrawText(g,toolTip,font,new Rectangle(rectangleTip.X+space/2,rectangleTip.Y+space/2,sizeTip.Width,sizeTip.Height),UiTheme.Text,colorSurface,textFormatFlags);
			}
			bitmap.Save(path,ImageFormat.Png);
		}

		[TestMethod]
		public void Gallery_PredetInDoubt() {
			string folder=Environment.GetEnvironmentVariable(VARIABLE_FOLDER)??"";
			if(folder=="") {
				Assert.Inconclusive("Opt-in: "+VARIABLE_FOLDER+" names the folder.");
			}
			Directory.CreateDirectory(folder);
			List<string> listFailed=new List<string>();
			List<string> listSaved=new List<string>();
			List<(string cell,string tip)> listTips=new List<(string,string)>();
			string dbName=DocScreenshotDb.NewName();
			bool isUnitTestBefore=ODBuild.IsUnitTest;
			CultureInfo? cultureInfoDefaultBefore=CultureInfo.DefaultThreadCurrentCulture;
			CultureInfo cultureInfo=new CultureInfo("en-US",false);
			CultureInfo.DefaultThreadCurrentCulture=cultureInfo;
			ApiRouting.FuncIsRoutedOverride=x => false;//the program's own data; no API is asked
			try {
				StaRunner.Run(() => {
					ODBuild.IsUnitTest=true;
					Thread.CurrentThread.CurrentCulture=Thread.CurrentThread.CurrentUICulture=cultureInfo;
					DocScreenshotDb.Create(dbName);
					long patNum=DocSampleData.Insert().PatNumSelected;
					FormOpenDental.PatNumCur=patNum;
					List<Procedure> listProcedures=Procedures.Refresh(patNum).FindAll(x => x.ProcStatus==ProcStat.TP).OrderByDescending(x => x.ProcFee).ToList();
					//Two claims waiting in Send Claims, one of which nobody knows whether it went.
					long clearinghouseNum=PrefC.GetLong(PrefName.ClearinghouseDefaultDent);
					DataCore.NonQ("UPDATE clearinghouse SET ResponsePath='',Description='Example Clearinghouse',CommBridge=0 WHERE ClearinghouseNum="+POut.Long(clearinghouseNum));
					Cache.Refresh(InvalidType.ClearHouses);
					string whereToLook=(string)typeof(Eclaims).GetMethod("GetWhereToLook",FLAGS)!.Invoke(null,new object[] { 214 })!;
					GroupPermissions.Insert(new GroupPermission { UserGroupNum=UserGroupAttaches.GetForUser(Security.CurUser.UserNum).First().UserGroupNum,PermType=EnumPermType.PredeterminationDecide });
					GroupPermissions.RefreshCache();
					long claimNumDoubt=AccountClaimDeliveryGallery.InsertClaim(patNum,"W");
					AccountClaimDeliveryGallery.InsertClaim(patNum,"W");
					UnconfirmedSends.Record(clearinghouseNum,Claims.GetQueueList(claimNumDoubt,0,0).ToList(),EtransType.ClaimSent,214,"Synthetic",whereToLook,1);
					DataCore.NonQ("UPDATE etrans SET DateTimeTrans='2026-12-22 15:05:00' WHERE Note LIKE '"+UnconfirmedSends.NoteStart+"%'");
					DesignSheetWindows.IsPrintingWithoutChildren=true;
					try {
						DesignSheetWindows.IsGridPaintedAtDpi=true;//at 150% the grids' text as large as Windows draws it
						foreach(int percent in new[] { 100,150 }) {
							DesignSheetWindows.PaintDpiScale=percent/100f;
							DocScreenshots.Save(folder,"1-treatment-plan-"+percent,listSaved,listFailed,() => DocScreenshots.DrawModule(EnumModuleType.TreatPlan,new ControlTreat(),control => {
								ControlTreat controlTreat=(ControlTreat)control;
								controlTreat.InitializeOnStartup();
								controlTreat.ModuleSelected(patNum);
								FillPredet(controlTreat,patNum,listProcedures.Select(x => x.ProcNum).ToList());
								listTips.Clear();
								foreach(DictionaryEntry dictionaryEntry in (IDictionary)typeof(ControlTreat).GetField("_dictPredetCells",FLAGS)!.GetValue(controlTreat)!) {
									PredetCell predetCell=(PredetCell)dictionaryEntry.Value!;
									GridRow gridRow=((GridOD)GridColumnFitTests.GetField(controlTreat,"gridMain")).ListGridRows[(int)dictionaryEntry.Key];
									if(gridRow.Tag is ProcTP procTP && procTP.ProcNumOrig==listProcedures[0].ProcNum) {
										listTips.Add((predetCell.Text,predetCell.ToolTip));
									}
								}
							},percent/100f));
							DocScreenshots.Save(folder,"3-send-claims-"+percent,listSaved,listFailed,() => DocScreenshots.DrawDialog(new FormClaimsSend(),form => {
								if(percent!=100) {
									LayOutAt(form,percent/100f);
									form.GetType().GetMethod("FillGrid",FLAGS)!.Invoke(form,new object[] { false,false });//its rows and columns at the scale
									form.GetType().GetMethod("FillHistory",FLAGS)!.Invoke(form,null);
								}
							}));
							DrawHover(Path.Combine(folder,"2-hover-text-"+percent+".png"),listTips.Single().cell,listTips.Single().tip,percent/100f);
						}
					}
					finally {
						DesignSheetWindows.IsPrintingWithoutChildren=false;
						DesignSheetWindows.IsGridPaintedAtDpi=false;
						DesignSheetWindows.PaintDpiScale=1f;
					}
				},TimeSpan.FromMinutes(10));
			}
			finally {
				ODBuild.IsUnitTest=isUnitTestBefore;
				CultureInfo.DefaultThreadCurrentCulture=cultureInfoDefaultBefore;
				ApiRouting.FuncIsRoutedOverride=null;
				typeof(ApiConnection).GetField("_isAddressRead",FLAGS)!.SetValue(null,false);
				FormOpenDental.PatNumCur=0;
				DocScreenshotDb.Drop(dbName);
				DocScreenshotDb.RestoreNoDatabaseGuard();
			}
			Assert.AreEqual(0,listFailed.Count,string.Join("; ",listFailed));
			Assert.AreEqual(4,listSaved.Count);
		}
	}
}
