using PetroVision.BLL.Security;

namespace PetroVision.BLL.Tests.Security;

public sealed class StreamUrlRedactorTests
{
    [Theory]
    [InlineData("rtsp://camera1:password@192.168.1.50:554/stream1", "rtsp://camera1:***@192.168.1.50:554/stream1")]
    [InlineData("rtsp://admin:p@ss@word@10.0.0.5/live", "rtsp://admin:***@10.0.0.5/live")]          // "@" inside the password
    [InlineData("rtsp://u:p:q@host", "rtsp://u:***@host")]
    [InlineData("http://10.0.0.7/video.cgi?user=admin&password=secret&channel=1", "http://10.0.0.7/video.cgi?user=admin&password=***&channel=1")]
    [InlineData("rtsp://u:p@host/path?token=abc#frag", "rtsp://u:***@host/path?token=***#frag")]
    public void Passwords_are_masked(string url, string expected)
        => Assert.Equal(expected, StreamUrlRedactor.Redact(url));

    [Theory]
    [InlineData("rtsp://10.0.0.5:554/h264")]
    [InlineData("rtsp://admin@10.0.0.5/live")]
    [InlineData("rtsp://admin:@10.0.0.5/live")]
    [InlineData("not a url")]
    public void Addresses_without_a_password_are_unchanged(string url)
        => Assert.Equal(url, StreamUrlRedactor.Redact(url));

    [Fact]
    public void Empty_stays_empty() => Assert.Equal(string.Empty, StreamUrlRedactor.Redact(null));
}
