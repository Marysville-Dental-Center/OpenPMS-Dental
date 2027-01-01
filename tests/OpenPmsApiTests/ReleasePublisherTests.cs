// UPDATE-API (docs/specs/update-through-api.md, section 6): publishing a release, a new release key and a refused release through the OpenPMS API, as since version 1.0. Synthetic files only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Api;
using ReleaseFlowTests;
using B=OpenPmsDentalBusiness;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class ReleasePublisherTests {
		private const int PART=4096;
		private FormsKit _kit=null!;
		private ECDsa _ecdsa=null!;
		private string _folder="";
		private readonly JsonObject _published=new JsonObject();
		private readonly List<JsonObject> _listFinished=new List<JsonObject>();
		///<summary>What the stand-in has of each archive, by its publish and name.</summary>
		private readonly Dictionary<string,SortedDictionary<long,byte[]>> _dictArchives=new Dictionary<string,SortedDictionary<long,byte[]>>();

		///<summary>Where the parts that were taken begin, in the order they came.</summary>
		private readonly List<long> _listPositions=new List<long>();
		private int _countPartsUntilFull=int.MaxValue;

		[TestInitialize]
		public void TestInitialize() {
			_kit=new FormsKit();
			_ecdsa=ECDsa.Create(ECCurve.NamedCurves.nistP256);
			_folder=Path.Combine(Path.GetTempPath(),"relpub_"+Guid.NewGuid().ToString("N"));
			Directory.CreateDirectory(_folder);
			byte[] arrayRandom=new byte[3*PART];
			new Random(5).NextBytes(arrayRandom);//doesn't compress, so the archive has several parts
			File.WriteAllBytes(Path.Combine(_folder,"OpenPmsDental.exe"),arrayRandom);
			File.WriteAllText(Path.Combine(_folder,"UpdateFileCopier.exe"),"synthetic copier");
			foreach(string name in new[] { "ReleaseVersion","BuildId","Manifest","Signature","RuntimeManifest","ReleaseKey","Program","Runtime" }) {
				_published[name]=null;
			}
			_kit.Api.Serve(ApiOperations.GetPublishedRelease,call => _published.DeepClone());
			_kit.Api.Serve(ApiOperations.PublishReleasePart,call => {
				(JsonObject body,byte[] file)=_kit.Api.ListFiles.Last();
				Assert.AreEqual(Convert.ToHexString(SHA256.HashData(file)).ToLowerInvariant(),(string?)body["Sha256"]);
				if(_listPositions.Count>=_countPartsUntilFull) {
					throw new FakeSetupListsApi.Refusal(503,"store_unavailable","No room");
				}
				_listPositions.Add((long)body["Position"]!);
				string key=(string)body["PublishKey"]!+" "+(string)body["Archive"]!;
				if(!_dictArchives.TryGetValue(key,out SortedDictionary<long,byte[]>? dictParts)) {
					_dictArchives.Add(key,dictParts=new SortedDictionary<long,byte[]>());
				}
				dictParts[(long)body["Position"]!]=file;
				long received=dictParts.Values.Sum(x => (long)x.Length);
				return new JsonObject { ["Received"]=received,["IsComplete"]=received==(long)body["ArchiveSize"]! };
			});
			_kit.Api.Serve(ApiOperations.FinishReleasePublish,call => {
				_listFinished.Add(call.Body.DeepClone().AsObject());
				return _published.DeepClone();
			});
		}

		[TestCleanup]
		public void TestCleanup() {
			ReleasesThroughApi.FuncIsOnOverride=null;
			_ecdsa.Dispose();
			_kit.Dispose();
			Directory.Delete(_folder,true);
		}

		private B.ReleasePublishSigner Signer(bool isThisComputer=true) {
			return new B.ReleasePublishSigner {
				FuncSign=(arrayManifest,shortFingerprint) => B.ReleaseSignResult.Signed(B.ReleaseSigning.SignManifest(_ecdsa,arrayManifest),_ecdsa.ExportSubjectPublicKeyInfo()),
				FuncIsThisComputer=x => isThisComputer };
		}

		private B.ReleaseKeyRow PublishedKey() {
			B.ReleaseKeyRow releaseKeyRow=B.ReleaseKeyRow.Create(_ecdsa.ExportSubjectPublicKeyInfo(),B.ReleaseKeyProvider.Software,"SERVER1",new DateTime(2026,12,1,0,0,0,DateTimeKind.Utc));
			_published["ReleaseKey"]=B.ReleaseSigning.EncodeRow(releaseKeyRow.Serialize());
			return releaseKeyRow;
		}

		private ReleasePublisher Publisher(B.ReleasePublishSigner? releasePublishSigner=null) {
			return new ReleasePublisher(_folder,new B.ReleaseIdentity { ReleaseVersion="0.9",BuildId=B.ForkReleases.ComputeBuildId(_folder) },"SERVER1",releasePublishSigner??Signer()) { PartBytes=PART };
		}

		private byte[] Received(JsonObject finished,string archive) {
			return _dictArchives[(string)finished["PublishKey"]!+" "+archive].Values.SelectMany(x => x).ToArray();
		}

		[TestMethod]
		public void InThisBuild_NothingIsPublishedThroughTheApi() {
			Assert.IsFalse(ReleasesThroughApi.IsOn);
		}

		[TestMethod]
		public void ASignedRelease_ArrivesWhole_WithItsSignature() {
			B.ReleaseKeyRow releaseKeyRow=PublishedKey();
			B.ReleaseManifest releaseManifest=Publisher().Publish();
			Assert.IsTrue(releaseManifest.IsSigned);
			JsonObject finished=_listFinished.Single();
			byte[] arrayManifest=Convert.FromBase64String((string)finished["Manifest"]!);
			byte[] arrayArchive=Received(finished,"Program");
			Assert.IsTrue(arrayArchive.Length>2*PART,"This test needs an archive of several parts.");
			Assert.AreEqual(releaseManifest.ArchiveSha256,Convert.ToHexString(SHA256.HashData(arrayArchive)).ToLowerInvariant());
			Assert.AreEqual(releaseManifest.Serialize(),Encoding.UTF8.GetString(arrayManifest));
			Assert.AreEqual(B.PublishedSignatureState.SignedWithPublishedKey,
				B.ReleaseKeys.GetPublishedSignatureState(arrayManifest,B.ReleaseSigning.DecodeRow((string)finished["Signature"]!),releaseKeyRow));
			Assert.IsTrue(finished.ContainsKey("RuntimeManifest") && finished["RuntimeManifest"]==null,"A release without a runtime of its own says so: "+finished.ToJsonString());
		}

		[TestMethod]
		public void WithoutAKey_ItGoesOutUnsigned() {
			Assert.IsFalse(Publisher().Publish().IsSigned);
			JsonObject finished=_listFinished.Single();
			Assert.IsTrue(finished.ContainsKey("Signature") && finished["Signature"]==null,finished.ToJsonString());
		}

		///<summary>The service's copy was older than the key. The first question makes it look, and the release is signed, not sent without a signature and refused after its last part.</summary>
		[TestMethod]
		public void AKeyThatTheServiceNamesOnlyTheSecondTime_SignsTheRelease() {
			int countAsked=0;
			_kit.Api.Serve(ApiOperations.GetPublishedRelease,call => {
				if(++countAsked==2) {
					PublishedKey();
				}
				return _published.DeepClone();
			});
			Assert.IsTrue(Publisher().Publish().IsSigned);
			Assert.AreEqual(2,countAsked);
			Assert.IsNotNull(_listFinished.Single()["Signature"]);
		}

		///<summary>The connection is lost in the middle. The same publish goes on with the archive it built, after the parts that arrived.</summary>
		[TestMethod]
		public void APublishThatWasCutOff_GoesOnWhereItWas() {
			PublishedKey();
			ReleasePublisher releasePublisher=Publisher();
			_countPartsUntilFull=2;
			ApiException apiException=Assert.Throws<ApiException>(() => releasePublisher.Publish());
			StringAssert.Contains(ReleasePublisher.GetMessage(apiException),"no room");
			CollectionAssert.AreEqual(new[] { 0L,PART },_listPositions);
			_countPartsUntilFull=int.MaxValue;
			B.ReleaseManifest releaseManifest=releasePublisher.Publish();
			Assert.AreEqual(2L*PART,_listPositions[2],"The parts that arrived are not sent again.");
			Assert.AreEqual(1,_dictArchives.Count,"One publish.");
			Assert.AreEqual(releaseManifest.ArchiveSha256,Convert.ToHexString(SHA256.HashData(Received(_listFinished.Single(),"Program"))).ToLowerInvariant());
		}

		///<summary>The words are the service's, as only it knows whose publish is in the way; the seconds are named only where it knows them.</summary>
		[TestMethod]
		public void APublishThatIsInTheWay_IsNamedInTheServicesWords_WithTheTimeToWait() {
			const string more=" It can take up to ten minutes. Look in Help > Update which release is published before you try again.";
			ReleasePublisher releasePublisher=Publisher();
			_kit.Api.Serve(ApiOperations.PublishReleasePart,call => throw new FakeSetupListsApi.Refusal(409,"publish_running","Another publish is under way",x => x["detail"]="Another computer is sending a release."));
			ApiException apiException=Assert.Throws<ApiException>(() => releasePublisher.Publish());
			Assert.AreEqual("Another computer is sending a release."+more,ReleasePublisher.GetMessage(apiException));
			Assert.IsFalse(apiException.ToLogLine().Contains("computer"),"The log has the code alone.");
			string Say(int? seconds,string detail) {
				ApiException ex=new ApiException("publishReleasePart",409,"publish_running","","Another publish is under way",seconds);
				typeof(ApiException).GetProperty(nameof(ApiException.UserDetail))!.SetValue(ex,detail);
				return ReleasePublisher.GetMessage(ex);
			}
			Assert.AreEqual("This computer is just sending a release. Try again in 12 seconds.",Say(12,"This computer is just sending a release."));
			Assert.AreEqual("This computer is just sending a release. Try again in a second.",Say(1,"This computer is just sending a release."));
			Assert.AreEqual("The server is finishing a release that was sent before."+more,Say(30,"The server is finishing a release that was sent before."));
			Assert.AreEqual("Another publish is under way."+more,Say(30,""),"without a detail the title");
			Assert.AreEqual("Another publish is under way."+more,Say(null,""));
		}

		///<summary>A refusal of the release itself: the next try asks what is published now and builds anew. Where the service named no key and there is one, the message says to wait; it advised to replace the
		///key, which every computer would then have to confirm.</summary>
		[TestMethod]
		public void ARefusedRelease_IsBuiltAnewForTheNextTry() {
			ReleasePublisher releasePublisher=Publisher();
			_kit.Api.Serve(ApiOperations.FinishReleasePublish,call => throw new FakeSetupListsApi.Refusal(409,"release_not_signed","Not signed"));
			B.ReleaseSigningException releaseSigningException=Assert.Throws<B.ReleaseSigningException>(() => releasePublisher.Publish());
			Assert.AreEqual(ReleasePublisher.KEY_NOT_KNOWN_YET,releaseSigningException.Message);
			StringAssert.Contains(releaseSigningException.Message,"Wait a minute, then publish again.");
			PublishedKey();//published meanwhile, from this computer
			_kit.Api.Serve(ApiOperations.FinishReleasePublish,call => { _listFinished.Add(call.Body.DeepClone().AsObject()); return _published.DeepClone(); });
			Assert.IsTrue(releasePublisher.Publish().IsSigned);
			Assert.AreEqual(2,_dictArchives.Count,"Another publish, with a key of its own.");
		}

		[TestMethod]
		public void TheRuntime_IsSentWhenItIsAnother_AndWhenTheServiceMissesIt() {
			SyntheticBuild.Write(_folder,"10.0.1",programSalt:"a");
			Publisher().Publish();
			JsonObject finished=_listFinished.Single();
			string runtimeManifest=(string)finished["RuntimeManifest"]!;
			B.ReleaseRuntimePart releaseRuntimePart=B.ReleaseRuntimePart.ParseManifest(Encoding.UTF8.GetString(Convert.FromBase64String(runtimeManifest)));
			Assert.AreEqual(releaseRuntimePart.ArchiveSha256,Convert.ToHexString(SHA256.HashData(Received(finished,"Runtime"))).ToLowerInvariant());
			_published["RuntimeManifest"]=runtimeManifest;
			_dictArchives.Clear();
			Publisher().Publish();
			Assert.IsFalse(_dictArchives.Keys.Any(x => x.EndsWith(" Runtime")),"The published runtime is the same.");
			Assert.AreEqual(runtimeManifest,(string?)_listFinished.Last()["RuntimeManifest"]);
			bool isMissing=true;
			_kit.Api.Serve(ApiOperations.FinishReleasePublish,call => {
				if(isMissing) {
					isMissing=false;
					throw new FakeSetupListsApi.Refusal(409,"parts_missing","Runtime from 0");
				}
				_listFinished.Add(call.Body.DeepClone().AsObject());
				return _published.DeepClone();
			});
			_dictArchives.Clear();
			B.ReleaseManifest releaseManifest=Publisher().Publish();
			finished=_listFinished.Last();
			Assert.AreEqual(releaseManifest.RuntimePart.ArchiveSha256,Convert.ToHexString(SHA256.HashData(Received(finished,"Runtime"))).ToLowerInvariant());
		}

		[TestMethod]
		public void ANewKey_AndARefusedRelease_AreTheServicesToWrite() {
			ReleasesThroughApi.FuncIsOnOverride=() => true;
			List<JsonObject> listBodies=new List<JsonObject>();
			_kit.Api.Serve(ApiOperations.ReplaceReleaseKey,call => { listBodies.Add(call.Body.DeepClone().AsObject()); return null; });
			_kit.Api.Serve(ApiOperations.LogReleaseRefusal,call => { listBodies.Add(call.Body.DeepClone().AsObject()); return null; });
			//No database is there: a line written into it would fail here.
			B.ReleaseKeyRow releaseKeyRow=B.ReleaseKeys.PublishKey(_ecdsa.ExportSubjectPublicKeyInfo(),B.ReleaseKeyProvider.Software,"SERVER1",new DateTime(2026,12,1,0,0,0,DateTimeKind.Utc),7,
				"SERVER1",isReplace:true);
			Assert.AreEqual(B.ReleaseSigning.EncodeRow(releaseKeyRow.Serialize()),(string?)listBodies[0]["ReleaseKey"]);
			B.ReleaseManifest releaseManifest=new B.ReleaseManifest { ReleaseVersion="0.9",BuildId=new string('a',64) };
			B.ReleaseKeys.LogSignatureRefusal(releaseManifest,B.UpdaterCodes.NOT_SIGNED,0,"WORKSTATION-1");
			FormsKit.AssertJson("{'BuildId':'"+releaseManifest.BuildId+"','Code':'not-signed','CompName':'WORKSTATION-1'}",listBodies[1]);
			Assert.AreEqual("",_kit.Server.GetRequests().Last().GetHeader("Authorization"),"The computer's certificate is enough: nobody has signed in yet.");
			_kit.Api.RefusalNext=new FakeSetupListsApi.Refusal(409,"release_replaced","Another release");
			B.ReleaseKeys.LogSignatureRefusal(releaseManifest,B.UpdaterCodes.NOT_SIGNED,0,"WORKSTATION-1");//the program goes on whatever the answer is
		}
	}
}
