function next() {
    $("#nextBtn").prop("disabled", true);
    if (choices && choices.length > 1) {
        vid = choices[0];
        $('#streamPlayer source').attr('src', "stream.mp4?vid=" + vid);
        $("#streamPlayer")[0].load();
        changing = true;
    }
}

$("#nextBtn").on("click", function () {
    next();
});

$("#streamPlayer")[0].addEventListener('ended', function () {
    next();
}, false);

var vidAuthor = "";
var vidTitle = "";
var vidDesc = "";
var vid = "";
var choices = [];
var changing = false;

function startLoop() {

    var r = function () {
        var playing = $("#streamPlayer")[0].played.length > 0;
        $.getJSON("update", { vid: vid, playing: playing })
          .done(function (data) {
              if (changing)
                  changing = false;
              else {
                  if (data.Choices)
                      choices = data.Choices;
                  //console.log(JSON.stringify(data));
                  if (playing) {
                      if (data.Choices && data.Choices.length > 1)
                          $("#nextBtn").prop("disabled", false);
                      else
                          $("#nextBtn").prop("disabled", true);
                      if (data.CurrentlyPlayingAuthor) {
                          if (vidAuthor != data.CurrentlyPlayingAuthor) {
                              vidAuthor = data.CurrentlyPlayingAuthor;
                              $("#author").text(data.CurrentlyPlayingAuthor);
                          }
                      }
                      if (data.CurrentlyPlayingName) {
                          if (vidTitle != data.CurrentlyPlayingName) {
                              vidTitle = data.CurrentlyPlayingName;
                              $("#name").text(data.CurrentlyPlayingName);
                          }
                      }
                      if (data.CurrentlyPlayingDesc) {
                          if (vidDesc != data.CurrentlyPlayingDesc) {
                              vidDesc = data.CurrentlyPlayingDesc;
                              $("#desc").html(data.CurrentlyPlayingDesc.replace(new RegExp("href=\\\"/", "g"), "href=\"http://youtube.com/"));
                          }
                      }
                  }
                  else {
                      next();
                  }
              }
              setTimeout(r, 1000);
          })
          .fail(function (jqxhr, textStatus, error) {
              var err = textStatus + ", " + error;
              console.log("Request Failed: " + err);
              setTimeout(r, 1000);
          });
    }
    setTimeout(r, 1000);
}
startLoop();