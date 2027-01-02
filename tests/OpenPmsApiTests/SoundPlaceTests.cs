// PARITY-WEB (docs/specs/parity-web.md, section 12): Pause and the place of a recording or voicemail, beside Play and Stop. The picture is opt-in: OPMS_PARITY_WEB_GALLERY names the folder.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.IO;
using System.Reflection;
using System.Windows;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Comm;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class SoundPlaceTests {
		private const BindingFlags FLAGS=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;

		private sealed class LongOutput:ICommSoundOutput {
			public TimeSpan Position { get; set; }=TimeSpan.FromSeconds(12);
			public TimeSpan Length => TimeSpan.FromSeconds(65);

			public string Play(byte[] bytes,CommAudioKind commAudioKind,Action actionEnded) {
				return "";
			}

			public void Stop() {
			}

			public void Pause() {
			}

			public void Resume() {
			}
		}

		private static T Get<T>(object owner,string name) {
			return (T)owner.GetType().GetField(name,FLAGS)!.GetValue(owner)!;
		}

		[TestMethod]
		public void Control_IsThereWhileASoundPlays_AndTheSliderGoesToAPlace() {
			WpfGalleryKit.RunSta(() => {
				string? folder=Environment.GetEnvironmentVariable("OPMS_PARITY_WEB_GALLERY");
				bool isDrawn=!string.IsNullOrEmpty(folder) && WpfGalleryKit.RendersWpf();//asked before anything is drawn; run the gallery alone
				LongOutput longOutput=new LongOutput();
				using CommSoundPlayer commSoundPlayer=new CommSoundPlayer(longOutput);
				CtrlSoundPlace ctrlSoundPlace=new CtrlSoundPlace();
				ctrlSoundPlace.Follow(commSoundPlayer);
				Assert.AreEqual(Visibility.Collapsed,ctrlSoundPlace.Visibility);
				Assert.AreEqual("",commSoundPlayer.Play(new ApiMedia(200,"audio/wav",FakeCommApi.MakeWav())));
				ctrlSoundPlace.Follow(commSoundPlayer);
				Assert.AreEqual(Visibility.Visible,ctrlSoundPlace.Visibility);
				Assert.AreEqual("0:12 / 1:05|Pause",Get<WpfControls.UI.Label>(ctrlSoundPlace,"labelPlace").Text+"|"+Get<WpfControls.UI.Button>(ctrlSoundPlace,"butPause").Text);
				Assert.AreEqual(TimeSpan.FromSeconds(12),longOutput.Position,"showing the place doesn't move it");
				Get<System.Windows.Controls.Slider>(ctrlSoundPlace,"slider").Value=40;
				Assert.AreEqual(TimeSpan.FromSeconds(40),longOutput.Position);
				typeof(CtrlSoundPlace).GetMethod("butPause_Click",FLAGS)!.Invoke(ctrlSoundPlace,new object?[] { null,EventArgs.Empty });
				ctrlSoundPlace.Follow(commSoundPlayer);
				Assert.IsTrue(commSoundPlayer.IsPaused);
				Assert.AreEqual("Resume",Get<WpfControls.UI.Button>(ctrlSoundPlace,"butPause").Text);
				if(isDrawn) {
					Directory.CreateDirectory(folder!);
					foreach(float scale in new[] { 1f,1.5f }) {
						WpfGalleryKit.Render(ctrlSoundPlace,Path.Combine(folder!,"new-sound-place-"+(scale==1f ? "100" : "150")+".png"),scale);
					}
				}
				commSoundPlayer.Stop();
				ctrlSoundPlace.Follow(commSoundPlayer);
				Assert.AreEqual(Visibility.Collapsed,ctrlSoundPlace.Visibility);
			});
		}
	}
}
