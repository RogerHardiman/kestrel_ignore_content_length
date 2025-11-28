using Microsoft.AspNetCore.Builder;
using System.Net;
using System.Net.Sockets;
using System.Text;

internal class Program
{
    private static void Main(string[] args)
    {
        int port = 8877;

        Console.WriteLine("Start Test on Port " + port);

        // Start a Server Task and a Client Task
        Task serverTask = Task.Run(() =>
        {
            var builder = WebApplication.CreateBuilder(args);

            builder.WebHost.ConfigureKestrel((context, serverOptions) =>
            {
                serverOptions.Listen(IPAddress.Any, port, listenOptions =>
                {
                    listenOptions.UseConnectionLogging();
                });
            });

            var app = builder.Build();

            ////////////////////////////////////////////////////
            /// MIDDLEWARE
            ////////////////////////////////////////////////////
            app.Use(async (context, next) =>
            {
                if (context.Request.Method == "POST" && context.Request.Path == "/test")
                {
                    Console.WriteLine("WORKAROUND. Content Length change from " + context.Request.ContentLength + " to " + long.MaxValue);
                    // RTSP over HTTP Clients send a Content Length of 32767. Change this to MaxValue
                    context.Request.ContentLength = long.MaxValue;
                    // THE BUG HERE IS THAT context.Request.Body still thinks the length is 32767 and not long.MaxValue
                }


                // Do work that can write to the Response.
                await next.Invoke();
            });


            ////////////////////////////////////////////////////
            /// Server implemented via app.Run()
            ////////////////////////////////////////////////////

            app.MapPost("/test", async (HttpContext context) =>
            {

                if (context.Request.Method == "POST" && context.Request.Path == "/test")
                {
                    // We will continually read from the POST until the Socket closes
                    Console.WriteLine("ContentLength is " + context.Request.ContentLength);

                    var httpStream = context.Request.Body;

                    long bytesReceived = 0;
                    bool IOError = false;
                    byte[] readBuffer = new byte[4096];

                    while (IOError == false && context.RequestAborted.IsCancellationRequested == false)
                    {
                        try
                        {
                            Console.WriteLine("About to read");
                            int readCount = await httpStream.ReadAsync(readBuffer, context.RequestAborted);
                            bytesReceived += readCount;
                            Console.WriteLine("Received=" + readCount + "  Total=" + bytesReceived);
                            if (readCount == 0)
                            {
                                Console.Write("HERE IS THE BUG. WE SHOULD NOT HAVE Zero bytes received");
                                IOError = true;
                            }
                        }
                        catch
                        {
                            Console.WriteLine("Exception Total=" + bytesReceived);
                            IOError = true;
                        }
                    }
                    Console.WriteLine("end of while loop");
                    return;
                }
                else
                {
                    return;
                }
            }); // End of MapPost

            app.Run();
        }); // End of Server Task

        Task sendTask = Task.Run(async () => {

            // Sleep 5 seconds to allow web server to start
            Thread.Sleep(5000);

            // Send some data
            StringBuilder headers = new StringBuilder();
            headers.Append("POST /test HTTP/1.1\r\n");
            headers.Append("Host: 127.0.0.1\r\n");
            headers.Append("x-sessioncookie: tD9hKgAAfB8ABCftAAAAAw\r\n");
            headers.Append("Content-Type: application/x-rtsp-tunnelled\r\n");
            headers.Append("Content-Length: 200\r\n");
            headers.Append("\r\n");

            try
            {
                TcpClient client = new TcpClient();
                client.Connect("127.0.0.1", port);
                byte[] payload = Encoding.UTF8.GetBytes(headers.ToString());
                client.GetStream().Write(payload, 0, payload.Length);
                client.GetStream().Flush();

                // Send more data every 1 second.
                // The Apple Spec tells us the POST here can run forever, regardless of the value in Content Length
                while (true)
                {
                    byte[] dataPayload = Encoding.UTF8.GetBytes(DateTime.UtcNow.ToString());
                    client.GetStream().Write(dataPayload, 0, dataPayload.Length);
                    client.GetStream().Flush();
                    Thread.Sleep(1000);
                }
            }
            catch
            {
                Console.WriteLine("Error - Data could not be sent");
            }
        });

        // keep application alive
        while (true)
        {
            Thread.Sleep(100);
        }
    }
}