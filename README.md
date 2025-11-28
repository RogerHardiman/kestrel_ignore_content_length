# kestrel_ignore_content_length
Project to test workarounds for ignoring the Content Length

RTSP over HTTP sends a HTTP POST with a Content-Length of 32767
But with continuous RTSP keepalives sent my FFMPEG, VLC and Live555(2016) the value of 32767 will be exceeded after 30 or 40 minutes
This causes Kestrel to Throw on a Read from the HTTP POST Body
Ths in turn causes VLC to stop streaming.

