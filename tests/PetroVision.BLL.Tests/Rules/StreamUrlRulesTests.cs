using System.ComponentModel.DataAnnotations;
using PetroVision.BLL.Rules;
using PetroVision.BLL.Validation;

namespace PetroVision.BLL.Tests.Rules;

public sealed class StreamUrlRulesTests
{
    [Theory]
    [InlineData("rtsp://192.168.1.20:554/stream1")]
    [InlineData("rtsp://admin:secret@192.168.1.20/stream2")]
    [InlineData("rtsps://cam.plant.local:322/live")]
    [InlineData("rtmp://10.0.0.4/live/cam")]
    [InlineData("http://192.168.1.30:8080/video")]           // phone camera (IP Webcam app)
    [InlineData("https://cam.plant.local/stream")]
    [InlineData("  rtsp://192.168.1.20/stream1  ")]          // pasted with spaces
    public void Camera_stream_urls_are_accepted(string url) => Assert.Null(StreamUrlRules.Problem(url));

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("192.168.1.20:554/stream1")]                // no scheme
    [InlineData("rtsp:/192.168.1.20/stream1")]
    [InlineData("ftp://192.168.1.20/stream1")]
    [InlineData("file:///etc/passwd")]
    [InlineData("/dev/video0")]                             // a USB camera is set on the AI engine, not here
    public void Anything_else_is_explained(string url) => Assert.NotNull(StreamUrlRules.Problem(url));

    [Fact]
    public void An_unsupported_scheme_is_named()
        => Assert.Contains("\"ftp\"", StreamUrlRules.Problem("ftp://192.168.1.20/stream1"));

    [Theory]
    [InlineData("rtsp://host/stream", 554)]
    [InlineData("rtsp://host:8554/stream", 8554)]
    [InlineData("rtsps://host/stream", 322)]
    [InlineData("http://host/video", 80)]
    public void The_port_falls_back_to_the_scheme_default(string url, int port)
        => Assert.Equal(port, StreamUrlRules.PortOf(new Uri(url)));

    private sealed class Form
    {
        [StreamUrl] public string? StreamUrl { get; set; }
    }

    private static List<ValidationResult> Validate(string? url)
    {
        var form = new Form { StreamUrl = url };
        var results = new List<ValidationResult>();
        Validator.TryValidateObject(form, new ValidationContext(form), results, validateAllProperties: true);
        return results;
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("rtsp://192.168.1.20/stream1")]
    public void The_attribute_leaves_empty_values_to_Required(string? url) => Assert.Empty(Validate(url));

    [Fact]
    public void The_attribute_reports_the_problem_on_the_field()
    {
        var error = Assert.Single(Validate("ftp://192.168.1.20/stream1"));
        Assert.Equal(["StreamUrl"], error.MemberNames);
        Assert.Contains("Unsupported stream type", error.ErrorMessage);
    }
}
