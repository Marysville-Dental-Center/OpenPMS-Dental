// SCRIBE-1c (docs/specs/scribe-1-dictation.md, sections 2, 5 and 8): rules beside dictation's windows: where the Dictation window opens, this computer's
// settings file, and the rows of recordings never sent.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness.Api.Speech;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class DictationWindowRulesTests {
		private static readonly Rectangle _rectangleArea=new Rectangle(0,0,1920,1040);
		private static readonly Size _size=new Size(536,353);

		[TestMethod]
		public void Place_BesideTheNote_ElseBelow_ElseOverTheWindowButNotItsNote() {
			Rectangle rectangleBeside=DictationWindowPlace.Get(_size,new Rectangle(200,150,1006,748),new Rectangle(310,270,870,230),_rectangleArea,4);
			Assert.AreEqual(new Point(1210,270),rectangleBeside.Location,"To the right, level with the note.");
			Assert.AreEqual(660-536,DictationWindowPlace.Get(_size,new Rectangle(664,100,1200,900),new Rectangle(700,150,900,200),_rectangleArea,4).Left,"To the left.");
			Rectangle rectangleBelow=DictationWindowPlace.Get(_size,new Rectangle(100,20,1700,600),new Rectangle(210,140,1500,230),_rectangleArea,4);
			Assert.AreEqual(new Point(210,624),rectangleBelow.Location,"Below it.");
			foreach(Rectangle rectangleArea in new[] { _rectangleArea,new Rectangle(-1280,0,1280,984),new Rectangle(0,0,1440,860) }) {
				Rectangle rectangleNote=new Rectangle(rectangleArea.Left+170,rectangleArea.Top+140,rectangleArea.Width-200,240);
				Rectangle rectangle=DictationWindowPlace.Get(_size,rectangleArea,rectangleNote,rectangleArea,4);//a window as large as the screen
				Assert.IsTrue(rectangleArea.Contains(rectangle),"Whole on the screen: "+rectangle);
				Assert.IsFalse(rectangle.IntersectsWith(rectangleNote),"Never over the note while there is room: "+rectangle);
			}
			Rectangle rectangleMain=DictationWindowPlace.Get(_size,_rectangleArea,Rectangle.Empty,_rectangleArea,4);
			Assert.AreEqual(new Point(1920-4-536,1040-4-353),rectangleMain.Location,"With no note: the main window's lower right corner.");
		}

		[TestMethod]
		public void Computer_KeepsItsSettings_AndTakesNothingOnTrust() {
			string folder=Directory.CreateTempSubdirectory("OpmsDictationComputer").FullName;
			try {
				string path=Path.Combine(folder,"sub",DictationComputer.FileName);
				DictationComputer dictationComputer=DictationComputer.Read(path);
				Assert.IsTrue(dictationComputer.IsTonesOn && dictationComputer.MicrophoneDeviceId=="" && dictationComputer.KeyDictate==0,"No file: the defaults.");
				new DictationComputer { MicrophoneDeviceId="{0.0.1.00000000}.{example}",KeyDictate=0x7C,IsTonesOn=false }.Write(path);
				dictationComputer=DictationComputer.Read(path);
				Assert.AreEqual("{0.0.1.00000000}.{example}",dictationComputer.MicrophoneDeviceId);
				Assert.AreEqual(0x7C,dictationComputer.KeyDictate);
				Assert.IsFalse(dictationComputer.IsTonesOn);
				foreach(string text in new[] { "not json","[]","null","{\"MicrophoneDeviceId\":\""+new string('x',400)+"\",\"KeyDictate\":99999}",new string(' ',20000) }) {
					File.WriteAllText(path,text,new UTF8Encoding(false));
					dictationComputer=DictationComputer.Read(path);
					Assert.IsTrue(dictationComputer.IsTonesOn && dictationComputer.MicrophoneDeviceId=="" && dictationComputer.KeyDictate==0,text.Length>20 ? "a long or wrong value" : text);
				}
			}
			finally {
				Directory.Delete(folder,recursive:true);
			}
		}

		[TestMethod]
		public void UnsentRows_SayWhatIsMissing_AndWhenTheyAreDeleted() {
			DateTimeOffset dateTimeNow=new DateTimeOffset(2026,12,21,15,0,0,TimeSpan.Zero);
			List<DictationUnsent> listUnsent=new List<DictationUnsent> {
				new DictationUnsent { Id="a",PatNum=12,Seconds=61,DateTimeCreated=dateTimeNow.AddDays(-6),Kind="GroupNote" },
				new DictationUnsent { Id="b",PatNum=12,Seconds=0,DateTimeCreated=dateTimeNow.AddHours(-1),Kind="GroupNote" } };
			List<MyDictationRow> listRows=MyDictationsLogic.GetUnsentRows(listUnsent,7,x => "Jane Sample",x => "Group note, 12/21",dateTimeNow,TimeZoneInfo.Utc,
				CultureInfo.GetCultureInfo("en-US"));
			CollectionAssert.AreEqual(new[] { "b","a" },listRows.Select(x => x.UnsentId).ToArray(),"The newest first.");
			Assert.AreEqual("",listRows[0].Length,"A crash left no length.");
			Assert.AreEqual("",listRows[0].Deleted);
			Assert.AreEqual("1:01",listRows[1].Length);
			Assert.AreEqual("Deleted on 12/22 if not sent",listRows[1].Deleted);
			Assert.IsTrue(listRows.All(x => x.JobNum==0 && x.State==DictationTexts.StateNotSent));
		}
	}
}
