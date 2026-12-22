// SCRIBE-2b (docs/port-notes/SCRIBE-2b.md): what was dictated and waits is on the tooth chart's screen at half strength, on both of its engines, and in no picture that
// leaves the screen: GetBitmap (prints, sheets, Images) and the pictures made in the background (the dashboard). Without a database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using SparksToothChart;
using SparksToothChart.Wpf3D;

namespace ToothChartImageTests {
	[TestClass]
	public class PendingTests {
		private const string SceneSaved="restored-adult";
		private const string SceneWaiting="treatment-plan";

		///<summary>Another wrapper with the scene that waits, as ControlChart paints it.</summary>
		private static ToothChartWrapper MakeWaiting(ToothChartWrapper wrapper) {
			ToothChartWrapper wrapperWaiting=wrapper.DrawMode==DrawingMode.Simple2D ? new ToothChartWrapper { Size=wrapper.Size } : WpfCharts.CreateWrapper(wrapper.Size);
			ChartScenes.Prepare(WpfCharts.CreateRelay(wrapperWaiting),ChartScenes.Get(SceneWaiting),ChartColorSet.Module);
			return wrapperWaiting;
		}

		private static Bitmap Paint(ToothChartWrapper wrapper) {
			Bitmap bitmap=new Bitmap(wrapper.Width,wrapper.Height);
			wrapper.DrawToBitmap(bitmap,new Rectangle(Point.Empty,wrapper.Size));
			return bitmap;
		}

		private static int CountDifferent(Bitmap bitmap,Bitmap bitmapOther) {
			Assert.AreEqual(bitmap.Size,bitmapOther.Size);
			return Enumerable.Range(0,bitmap.Height).Sum(y => Enumerable.Range(0,bitmap.Width).Count(x => bitmap.GetPixel(x,y).ToArgb()!=bitmapOther.GetPixel(x,y).ToArgb()));
		}

		///<summary>Every pixel of bitmapMixed is halfway between the two others, within what rounding and a second pass over text give.</summary>
		private static void AssertHalfway(Bitmap bitmapMixed,Bitmap bitmapSaved,Bitmap bitmapWaiting,int tolerance) {
			for(int y=0;y<bitmapMixed.Height;y++) {
				for(int x=0;x<bitmapMixed.Width;x++) {
					Color colorMixed=bitmapMixed.GetPixel(x,y);
					Color colorSaved=bitmapSaved.GetPixel(x,y);
					Color colorWaiting=bitmapWaiting.GetPixel(x,y);
					int difference=Math.Max(Math.Abs(colorMixed.R-(colorSaved.R+colorWaiting.R)/2),Math.Max(Math.Abs(colorMixed.G-(colorSaved.G+colorWaiting.G)/2),
						Math.Abs(colorMixed.B-(colorSaved.B+colorWaiting.B)/2)));
					if(difference>tolerance) {
						Assert.Fail("At "+x+","+y+": "+colorMixed+" of "+colorSaved+" and "+colorWaiting);
					}
				}
			}
		}

		[TestMethod]
		public void Simple2D_HalfStrengthOnTheScreen_NotInAPicture() {
			StaRunner.Run(() => {
				using ToothChartWrapper wrapper=new ToothChartWrapper { Size=ChartScenes.SizeModule.Size };
				ToothChartRelay relay=WpfCharts.CreateRelay(wrapper);
				ChartScenes.Prepare(relay,ChartScenes.Get(SceneSaved),ChartColorSet.Module);
				Assert.AreEqual(DrawingMode.Simple2D,wrapper.DrawMode);
				Assert.AreNotEqual(IntPtr.Zero,wrapper.Handle);
				using Bitmap bitmapScreenBefore=Paint(wrapper);
				using Bitmap bitmapPictureBefore=relay.GetBitmap();
				using ToothChartWrapper wrapperWaiting=MakeWaiting(wrapper);
				Assert.AreNotEqual(IntPtr.Zero,wrapperWaiting.Handle);
				using Bitmap bitmapWaiting=Paint(wrapperWaiting);
				Assert.IsTrue(CountDifferent(bitmapScreenBefore,bitmapWaiting)>100,"The two scenes differ.");
				wrapper.SetPending(wrapperWaiting.TcData);
				using(Bitmap bitmapScreen=Paint(wrapper)) {
					AssertHalfway(bitmapScreen,bitmapScreenBefore,bitmapWaiting,tolerance:3);
				}
				using(Bitmap bitmapPicture=relay.GetBitmap()) {
					Assert.AreEqual(0,CountDifferent(bitmapPictureBefore,bitmapPicture),"What is printed or saved has nothing that waits.");
				}
				using(Bitmap bitmapScreen=Paint(wrapper)) {
					Assert.IsTrue(CountDifferent(bitmapScreenBefore,bitmapScreen)>100,"And the screen still has it after a picture was made.");
				}
				wrapper.SetPending(null);
				using(Bitmap bitmapScreen=Paint(wrapper)) {
					Assert.AreEqual(0,CountDifferent(bitmapScreenBefore,bitmapScreen));
				}
				Assert.ThrowsExactly<ArgumentException>(() => wrapper.SetPending(wrapper.TcData));
			});
		}

		///<summary>What is the same in both keeps its colour exactly, so the chart itself is not dimmed.</summary>
		[TestMethod]
		public void TheMix_IsHalfOfEach_AndTheChartsOwnWhereBothAgree() {
			ToothChartRenderResult Make(params byte[] arrayPixels) {
				ToothChartRenderResult toothChartRenderResult=(ToothChartRenderResult)System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(typeof(ToothChartRenderResult));
				toothChartRenderResult.PixelsBgra=arrayPixels;
				return toothChartRenderResult;
			}
			ToothChartRenderResult Mix(ToothChartRenderResult result,ToothChartRenderResult other) {
				return (ToothChartRenderResult)typeof(ToothChartRenderResult).GetMethod("MixWith",BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(result,new object[] { other });
			}
			ToothChartRenderResult saved=Make(10,200,33,255);
			CollectionAssert.AreEqual(new byte[] { 10,100,34,255 },Mix(saved,Make(10,0,34,255)).PixelsBgra);
			CollectionAssert.AreEqual(new byte[] { 10,200,33,255 },saved.PixelsBgra,"The chart's own picture stays as it was.");
			Assert.AreSame(saved,Mix(saved,null),"The one that waits could not be made: the chart alone");
			Assert.AreSame(saved,Mix(saved,Make(1,2)));
		}

		[TestMethod]
		public void Wpf3D_HalfStrengthOnTheScreen_NotInAPicture() {
			WpfSession.RequireRendering();//inconclusive where WPF draws nothing (a disconnected session)
			WpfLiveViewTests.RequireDesktop();
			StaRunner.Run(() => {
				using Form form=WpfCharts.CreateOffscreenForm(ChartScenes.SizeModule.Size);
				ToothChartWrapper wrapper=WpfCharts.CreateWrapper(ChartScenes.SizeModule.Size);
				wrapper.WpfDrawInSoftware=true;
				form.Controls.Add(wrapper);
				form.Show();
				ToothChartImageHost toothChartImageHost=wrapper.ImageHostWpf;
				ToothChartRelay relay=WpfCharts.CreateRelay(wrapper);
				ChartScenes.Prepare(relay,ChartScenes.Get(SceneSaved),ChartColorSet.Module);
				Assert.IsTrue(WpfRendererTests.PumpUntil(() => toothChartImageHost.CountImagesReceived>=1 && !toothChartImageHost.IsRenderInFlight,20000));
				using Bitmap bitmapScreenBefore=toothChartImageHost.GetBitmapShown();
				using Bitmap bitmapPictureBefore=relay.GetBitmap();
				using ToothChartWrapper wrapperWaiting=MakeWaiting(wrapper);
				using Bitmap bitmapWaiting=wrapperWaiting.GetBitmap();
				int countImages=toothChartImageHost.CountImagesReceived;
				wrapper.SetPending(wrapperWaiting.TcData);
				Assert.IsTrue(WpfRendererTests.PumpUntil(() => toothChartImageHost.CountImagesReceived>countImages && !toothChartImageHost.IsRenderInFlight,20000));
				using(Bitmap bitmapScreen=toothChartImageHost.GetBitmapShown()) {
					AssertHalfway(bitmapScreen,bitmapScreenBefore,bitmapWaiting,tolerance:2);
				}
				using(Bitmap bitmapPicture=relay.GetBitmap()) {
					Assert.AreEqual(0,CountDifferent(bitmapPictureBefore,bitmapPicture),"What is printed or saved has nothing that waits.");
				}
				List<Bitmap> listBitmaps=new List<Bitmap>();
				ToothChartBitmapRequest toothChartBitmapRequest=relay.RequestBitmapInBackground();
				toothChartBitmapRequest.SetActionDone(listBitmaps.Add);
				Assert.IsTrue(WpfRendererTests.PumpUntil(() => toothChartBitmapRequest.IsDone,20000));
				using(Bitmap bitmap=listBitmaps.Single()) {
					Assert.AreEqual(0,CountDifferent(bitmapPictureBefore,bitmap),"Nor has the dashboard's.");
				}
				countImages=toothChartImageHost.CountImagesReceived;
				wrapper.SetPending(null);
				Assert.IsTrue(WpfRendererTests.PumpUntil(() => toothChartImageHost.CountImagesReceived>countImages && !toothChartImageHost.IsRenderInFlight,20000));
				using(Bitmap bitmapScreen=toothChartImageHost.GetBitmapShown()) {
					Assert.AreEqual(0,CountDifferent(bitmapScreenBefore,bitmapScreen));
				}
				wrapper.Dispose();
				form.Close();
			});
		}
	}
}
