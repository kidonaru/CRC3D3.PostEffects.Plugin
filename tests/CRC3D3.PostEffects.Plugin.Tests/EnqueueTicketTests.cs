using Xunit;

namespace CRC3D3.PostEffects.Plugin.Tests
{
    public class EnqueueTicketTests
    {
        [Fact]
        public void Ticket_NeverIssued_DoesNotRun()
        {
            var ticket = new EnqueueTicket();

            Assert.False(ticket.TryConsume(0, 0));
            Assert.False(ticket.TryConsume(0, int.MinValue));
        }

        [Fact]
        public void Ticket_AnyFrameValue_RunsOnce()
        {
            var ticket = new EnqueueTicket();
            ticket.Issue(1, int.MinValue);

            Assert.True(ticket.TryConsume(1, int.MinValue));
            Assert.False(ticket.TryConsume(1, int.MinValue));
        }

        [Fact]
        public void Ticket_IssuedCameraAndFrame_RunsOnce()
        {
            var ticket = new EnqueueTicket();
            ticket.Issue(1, 10);

            Assert.True(ticket.TryConsume(1, 10));
            Assert.False(ticket.TryConsume(1, 10));
        }

        [Fact]
        public void Ticket_CarriedOverToOtherCamera_DoesNotRun()
        {
            var ticket = new EnqueueTicket();
            ticket.Issue(1, 10);

            Assert.False(ticket.TryConsume(2, 10));
            Assert.False(ticket.TryConsume(2, 11));
        }

        [Fact]
        public void Ticket_CarriedOverToNextFrame_RunsOnlyForNewIssue()
        {
            var ticket = new EnqueueTicket();
            ticket.Issue(1, 10);
            Assert.False(ticket.TryConsume(1, 11));

            ticket.Issue(1, 11);
            Assert.True(ticket.TryConsume(1, 11));
            Assert.False(ticket.TryConsume(1, 11));
        }
    }
}
