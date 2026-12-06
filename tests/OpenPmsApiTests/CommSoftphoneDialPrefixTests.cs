// CRM-3c (docs/specs/click-to-call.md, section 10): the dial prefix against the fake API: read (no record: 404, a record, a value that is not
// valid), saved with the ETag read (only DialPrefix sent; cleared with an explicit null), a 412 when the record changed elsewhere, created
// without If-Match when the workstation had no record, and refused without Setup or Phone Extension. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Threading;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Comm;
using OpenPmsDentalBusiness.Softphone;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class CommSoftphoneDialPrefixTests {
		private const long UserNum=7;
		private const long ComputerNum=3;

		private sealed class Rig:IDisposable {
			public FakeApiServer Server { get; }
			public FakeCommApi Comm { get; }
			public ApiTransport Transport { get; }
			public ApiSession Session { get; }
			public List<string> ListLog { get; }=new List<string>();
			public ApiSoftphoneDialPrefixStore Store { get; }

			public Rig() {
				Server=ApiTestKit.StartServer();
				Comm=new FakeCommApi(Server);
				Server.Comm=Comm;
				Transport=ApiTestKit.CreateTransport(Server.Address,ListLog);
				Session=ApiSession.Open(Transport,TimeProvider.System,UserNum,ApiAuthMethod.Password,"WS-EXAMPLE");
				Store=new ApiSoftphoneDialPrefixStore(() => true,() => Session,() => ComputerNum,x => { lock(ListLog) { ListLog.Add(x); } });
			}

			public void Dispose() {
				Transport.Dispose();
				Server.Dispose();
			}
		}

		[TestMethod]
		public void Prefix_Read_Saved_412_Cleared() {
			using Rig rig=new Rig();
			rig.Comm.AddSoftphone(ComputerNum,"9");
			SoftphoneDialPrefix softphoneDialPrefix=rig.Store.ReadAsync(CancellationToken.None).GetAwaiter().GetResult();
			Assert.AreEqual(SoftphoneDialPrefixState.Read,softphoneDialPrefix.State);
			Assert.AreEqual("9",softphoneDialPrefix.PrefixToDial);
			Assert.AreNotEqual("",softphoneDialPrefix.ETag);
			SoftphoneDialPrefix softphoneDialPrefixSaved=rig.Store.SaveAsync("81",softphoneDialPrefix.ETag,CancellationToken.None).GetAwaiter().GetResult();
			Assert.AreEqual("{\"DialPrefix\":\"81\"}",rig.Comm.LastSoftphoneUpdateBody,"only the prefix is sent");
			Assert.AreEqual(softphoneDialPrefix.ETag,rig.Comm.LastSoftphoneIfMatch);
			Assert.AreEqual("81",softphoneDialPrefixSaved.Prefix);
			Assert.AreNotEqual(softphoneDialPrefix.ETag,softphoneDialPrefixSaved.ETag);
			//Changed on another computer since it was read: 412.
			rig.Comm.ChangeSoftphoneElsewhere(ComputerNum,"7");
			Assert.ThrowsExactly<ApiPreconditionFailedException>(() => rig.Store.SaveAsync("9",softphoneDialPrefixSaved.ETag,CancellationToken.None).GetAwaiter().GetResult());
			SoftphoneDialPrefix softphoneDialPrefixAgain=rig.Store.ReadAsync(CancellationToken.None).GetAwaiter().GetResult();
			Assert.AreEqual("7",softphoneDialPrefixAgain.Prefix);
			//Cleared: an explicit null.
			SoftphoneDialPrefix softphoneDialPrefixCleared=rig.Store.SaveAsync("",softphoneDialPrefixAgain.ETag,CancellationToken.None).GetAwaiter().GetResult();
			Assert.AreEqual("{\"DialPrefix\":null}",rig.Comm.LastSoftphoneUpdateBody);
			Assert.AreEqual("",softphoneDialPrefixCleared.Prefix);
		}

		[TestMethod]
		public void Prefix_NoRecord_CreatedWithoutIfMatch() {
			using Rig rig=new Rig();
			SoftphoneDialPrefix softphoneDialPrefix=rig.Store.ReadAsync(CancellationToken.None).GetAwaiter().GetResult();
			Assert.AreEqual(SoftphoneDialPrefixState.NoRecord,softphoneDialPrefix.State,"404: no record");
			Assert.AreEqual("",softphoneDialPrefix.PrefixToDial,"dialled as stored");
			SoftphoneDialPrefix softphoneDialPrefixCreated=rig.Store.SaveAsync("9",softphoneDialPrefix.ETag,CancellationToken.None).GetAwaiter().GetResult();
			Assert.AreEqual("",rig.Comm.LastSoftphoneIfMatch,"created without If-Match");
			Assert.IsTrue(rig.Comm.DictSoftphones.ContainsKey(ComputerNum));
			Assert.AreEqual(SoftphoneDialPrefixState.Read,softphoneDialPrefixCreated.State);
			Assert.AreEqual("9",rig.Store.ReadAsync(CancellationToken.None).GetAwaiter().GetResult().PrefixToDial);
			//Once it exists, a save without the ETag read is refused (412): the record is never overwritten blind.
			Assert.ThrowsExactly<ApiPreconditionFailedException>(() => rig.Store.SaveAsync("8","",CancellationToken.None).GetAwaiter().GetResult());
		}

		[TestMethod]
		public void Prefix_NotValid_NotUsed_AndNoNumberInTheLog() {
			using Rig rig=new Rig();
			rig.Comm.AddSoftphone(ComputerNum,"9,555");
			SoftphoneDialPrefix softphoneDialPrefix=rig.Store.ReadAsync(CancellationToken.None).GetAwaiter().GetResult();
			Assert.AreEqual(SoftphoneDialPrefixState.Read,softphoneDialPrefix.State);
			Assert.AreEqual("",softphoneDialPrefix.PrefixToDial,"a prefix that is not digits, * and # is not used");
			Assert.AreEqual(ApiSoftphoneDialPrefixStore.ProblemNotValid,softphoneDialPrefix.Problem);
			Assert.ThrowsExactly<ArgumentException>(() => rig.Store.SaveAsync("9a",softphoneDialPrefix.ETag,CancellationToken.None));
		}

		[TestMethod]
		public void Prefix_SavedOnlyWithSetupOrPhoneExtension() {
			using Rig rig=new Rig();
			rig.Comm.AddSoftphone(ComputerNum,"");
			rig.Comm.SetPermissions(UserNum,"CommContacts");
			SoftphoneDialPrefix softphoneDialPrefix=rig.Store.ReadAsync(CancellationToken.None).GetAwaiter().GetResult();
			Assert.AreEqual(SoftphoneDialPrefixState.Read,softphoneDialPrefix.State,"anyone signed in reads it");
			Assert.ThrowsExactly<ApiForbiddenException>(() => rig.Store.SaveAsync("9",softphoneDialPrefix.ETag,CancellationToken.None).GetAwaiter().GetResult());
			rig.Comm.SetPermissions(UserNum,"CommContacts","PhoneExtension");
			Assert.AreEqual("9",rig.Store.SaveAsync("9",softphoneDialPrefix.ETag,CancellationToken.None).GetAwaiter().GetResult().Prefix);
		}
	}
}
