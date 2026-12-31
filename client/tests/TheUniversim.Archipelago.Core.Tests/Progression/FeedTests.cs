using TheUniversim.Archipelago.Core.Connection;
using TheUniversim.Archipelago.Core.Progression;
namespace TheUniversim.Archipelago.Core.Tests.Progression;

public class FeedTests
{
    private readonly ActivityFeed feed=new(SyncRules.Load());
    private const long Tools=35273001;
    private static ReceivedItemsSnapshot Snapshot(params ReceivedItem[] items)=>new(items);

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void CombinesOwnCheckAndReceiptInEitherOrder(bool first)
    {
        feed.Restore(1,[],ReceivedItemsSnapshot.Empty);
        if(first) feed.Confirm([Tools],0);
        var items=Snapshot(new ReceivedItem(35272100,Tools,1));
        feed.Receive(items,_=>"Player",.1);
        feed.Confirm([Tools],.2);
        Assert.Null(feed.Flush(.2));
        Assert.Equal("Primitive Tools  |  Found Primitive Tools - Gathering and Resources",feed.Flush(.6));
        feed.Receive(items,_=>"Player",1);
        feed.Confirm([Tools],1);
        Assert.Null(feed.Flush(5));
        Assert.Single(feed.History);
    }

    [Fact]
    public void SendNeedsConfirmationAndIsPlainText()
    {
        feed.Restore(1,[],ReceivedItemsSnapshot.Empty);
        feed.Sent(Tools,"Lantern","<b>Guest\n");
        Assert.Null(feed.Flush(15));
        feed.Confirm([Tools],16);
        feed.Flush(16);
        Assert.Equal("Primitive Tools  |  Sent Lantern to (b)Guest ",feed.Flush(18));
    }

    [Fact]
    public void ReplayIsQuietAndNewBatchHasEveryReceipt()
    {
        var items=Enumerable.Range(0,6).Select(i=>new ReceivedItem(35272100+i,200+i,2)).ToArray();
        feed.Restore(1,[Tools],Snapshot(items[0]));
        feed.Receive(Snapshot(items[0]),_=>"Guest",0);
        feed.Confirm([Tools],0);
        Assert.Null(feed.Flush(1));
        feed.Receive(Snapshot(items),_=>"Guest",2);
        Assert.Contains("+2 more",feed.Flush(3));
        Assert.Equal(5,feed.History.Count);
        Assert.All(feed.History,line=>Assert.Contains("from Guest",line));
        feed.Restore(1,[Tools],Snapshot(items));
        Assert.Null(feed.Flush(6));
    }

    [Fact]
    public void MissingItemPrintStillShowsConfirmedCheck()
    {
        feed.Restore(1,[],ReceivedItemsSnapshot.Empty);
        feed.Confirm([Tools],0);
        Assert.Null(feed.Flush(.1));
        feed.Flush(1);
        Assert.Equal("Checked Primitive Tools",feed.Flush(2));
    }
}
