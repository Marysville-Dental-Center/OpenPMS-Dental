// Dictation's WAV file (SCRIBE-1b): its bytes, a file a crash left open, and files that are not one.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Api.Speech;

namespace DictationTests {
	[TestClass]
	public class PcmWavFileTests {
		private readonly TempFolder _tempFolder=new TempFolder();

		[TestCleanup]
		public void Cleanup() {
			_tempFolder.Dispose();
		}

		private static byte[] GetWhole(int samples) {
			return PcmWavFile.GetHeader(samples*2).Concat(Enumerable.Range(0,samples*2).Select(x => (byte)x)).ToArray();
		}

		[TestMethod]
		public void Write_GivesTheExactBytes() {
			string path=_tempFolder.GetPath("a.wav");
			using(PcmWavFile pcmWavFile=PcmWavFile.Create(path)) {
				pcmWavFile.Write(new short[] { 1,-2 });
				pcmWavFile.Write(new short[] { 0x1234 });
				Assert.AreEqual(3L,pcmWavFile.SampleCount);
				pcmWavFile.Close();
			}
			byte[] expected=new byte[] {
				(byte)'R',(byte)'I',(byte)'F',(byte)'F',42,0,0,0,(byte)'W',(byte)'A',(byte)'V',(byte)'E',
				(byte)'f',(byte)'m',(byte)'t',(byte)' ',16,0,0,0,
				1,0,//the format tag
				1,0,//channels
				0x80,0x3E,0,0,//16,000 samples a second
				0,0x7D,0,0,//32,000 bytes a second
				2,0,16,0,
				(byte)'d',(byte)'a',(byte)'t',(byte)'a',6,0,0,0,
				1,0,0xFE,0xFF,0x34,0x12 };
			CollectionAssert.AreEqual(expected,File.ReadAllBytes(path));
		}

		[TestMethod]
		public void Write_ManyPieces_ReadsBackTheSame() {
			string path=_tempFolder.GetPath("b.wav");
			Random random=new Random(3);
			List<short> listSamples=new List<short>();
			using(PcmWavFile pcmWavFile=PcmWavFile.Create(path)) {
				for(int i=0;i<200;i++) {
					short[] samples=Enumerable.Range(0,random.Next(0,900)).Select(x => (short)random.Next(-32768,32768)).ToArray();
					listSamples.AddRange(samples);
					pcmWavFile.Write(samples);
				}
				pcmWavFile.Close();
				pcmWavFile.Close();//again: nothing happens
			}
			Assert.AreEqual(PcmWavFile.HeaderBytes+listSamples.Count*2L,new FileInfo(path).Length);
			CollectionAssert.AreEqual(listSamples,PcmWavFile.ReadSamples(path,out string problem));
			Assert.AreEqual("",problem);
		}

		[TestMethod]
		public void Create_AFileThatIsThere_IsRefusedAndKept() {
			string path=_tempFolder.GetPath("c.wav");
			File.WriteAllText(path,"kept");
			Assert.ThrowsExactly<IOException>(() => PcmWavFile.Create(path));
			Assert.AreEqual("kept",File.ReadAllText(path));
		}

		[TestMethod]
		public void Repair_AfterACrash_GivesTheLengthsOfTheFile() {
			string path=_tempFolder.GetPath("d.wav");
			using(PcmWavFile pcmWavFile=PcmWavFile.Create(path)) {
				pcmWavFile.Write(new short[40000]);
			}//let go without Close, as a crash does
			using(FileStream fileStream=new FileStream(path,FileMode.Append)) {
				fileStream.WriteByte(7);//half a sample
			}
			long bytes=new FileInfo(path).Length;
			using(FileStream fileStream=File.OpenRead(path)) {
				Assert.IsNull(PcmWavFile.Check(fileStream,out string problemOpen));
				Assert.AreEqual("The file's RIFF length is not its size.",problemOpen);
			}
			TimeSpan? length=PcmWavFile.Repair(path,out string problem);
			Assert.AreEqual("",problem);
			Assert.AreEqual(bytes-1,new FileInfo(path).Length);
			Assert.AreEqual((bytes-1-44)/2/16000.0,length!.Value.TotalSeconds,1e-9);
			Assert.IsTrue(length.Value.TotalSeconds>=2.5-0.2,"A crash loses at most a fifth of a second.");
			byte[] repaired=File.ReadAllBytes(path);
			Assert.IsNotNull(PcmWavFile.ReadSamples(path,out problem),problem);
			//Again: a whole file stays as it is.
			Assert.AreEqual(length,PcmWavFile.Repair(path,out problem));
			CollectionAssert.AreEqual(repaired,File.ReadAllBytes(path));
		}

		[TestMethod]
		public void Repair_AFileThatIsNotOurs_IsLeftAlone() {
			byte[] extensible=GetWhole(100);
			extensible[20]=0xFE;
			extensible[21]=0xFF;
			foreach(byte[] bytes in new[] { new byte[0],new byte[43],new byte[5000],extensible }) {
				string path=_tempFolder.GetPath(Guid.NewGuid().ToString("N")+".wav");
				File.WriteAllBytes(path,bytes);
				Assert.IsNull(PcmWavFile.Repair(path,out string problem));
				Assert.AreNotEqual("",problem);
				CollectionAssert.AreEqual(bytes,File.ReadAllBytes(path));
			}
		}

		[TestMethod]
		public void Check_EveryHeaderByteCounts() {
			byte[] whole=GetWhole(100);
			Assert.AreEqual(TimeSpan.FromMilliseconds(6.25),PcmWavFile.Check(new MemoryStream(whole),out string problem));
			Assert.AreEqual("",problem);
			for(int i=0;i<PcmWavFile.HeaderBytes;i++) {
				foreach(byte change in new byte[] { 1,0x80 }) {
					byte[] bytes=(byte[])whole.Clone();
					bytes[i]^=change;
					Assert.IsNull(PcmWavFile.Check(new MemoryStream(bytes),out problem),"Byte "+i);
					Assert.AreNotEqual("",problem);
				}
			}
		}

		[TestMethod]
		public void Check_HostileFiles_AreRefused() {
			byte[] whole=GetWhole(100);
			AssertRefused(new byte[0],"The file is shorter than a WAV header.");
			AssertRefused(whole.Take(43).ToArray(),"The file is shorter than a WAV header.");
			AssertRefused(whole.Take(200).ToArray(),"The file's RIFF length is not its size.");
			AssertRefused(whole.Concat(new byte[1]).ToArray(),"The file's RIFF length is not its size.");
			byte[] extensible=(byte[])whole.Clone();
			extensible[20]=0xFE;
			extensible[21]=0xFF;
			AssertRefused(extensible,"The file's format tag is not 1 (PCM).");
			byte[] huge=(byte[])whole.Clone();
			for(int i=0;i<4;i++) {
				huge[4+i]=0xFF;
				huge[40+i]=0xFF;
			}
			AssertRefused(huge,"The file's RIFF length is not its size.");
			byte[] odd=PcmWavFile.GetHeader(3).Concat(new byte[3]).ToArray();
			AssertRefused(odd,"The file ends in the middle of a sample.");
		}

		[TestMethod]
		public void Check_MoreSoundThanAllowed_IsRefused() {
			byte[] whole=GetWhole(100);
			Assert.IsNotNull(PcmWavFile.Check(new MemoryStream(whole),out string _,maxDataBytes:200));
			Assert.IsNull(PcmWavFile.Check(new MemoryStream(whole),out string problem,maxDataBytes:199));
			Assert.AreEqual("The file holds more sound than allowed.",problem);
			Assert.AreEqual(30*60*32000L,PcmWavFile.MaxDataBytesDefault);
		}

		private static void AssertRefused(byte[] bytes,string problemExpected) {
			Assert.IsNull(PcmWavFile.ReadSamples(new MemoryStream(bytes),out string problem));
			Assert.AreEqual(problemExpected,problem);
		}
	}

	///<summary>A folder of this test's own, removed when the test ends.</summary>
	internal sealed class TempFolder:IDisposable {
		private readonly string _path=Path.Combine(Path.GetTempPath(),"DictationTests-"+Guid.NewGuid().ToString("N"));

		public TempFolder() {
			Directory.CreateDirectory(_path);
		}

		public string GetPath(string fileName) {
			return Path.Combine(_path,fileName);
		}

		public string[] GetFiles() {
			return Directory.GetFiles(_path);
		}

		public void Dispose() {
			Directory.Delete(_path,recursive:true);
		}
	}
}
