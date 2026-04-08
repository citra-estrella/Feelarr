#!/bin/bash

outputFolder=_output
artifactsFolder=_artifacts
uiFolder="$outputFolder/UI"
framework="${FRAMEWORK:=net6.0}"

rm -rf $artifactsFolder
mkdir $artifactsFolder

for runtime in _output/*
do
  name="${runtime##*/}"
  folderName="$runtime/$framework"
  feelarrFolder="$folderName/Feelarr"
  archiveName="Feelarr.$BRANCH.$FEELARR_VERSION.$name"

  if [[ "$name" == 'UI' ]]; then
    continue
  fi
    
  echo "Creating package for $name"

  echo "Copying UI"
  cp -r $uiFolder $feelarrFolder
  
  echo "Setting permissions"
  find $feelarrFolder -name "ffprobe" -exec chmod a+x {} \;
  find $feelarrFolder -name "Feelarr" -exec chmod a+x {} \;
  find $feelarrFolder -name "Feelarr.Update" -exec chmod a+x {} \;
  
  if [[ "$name" == *"osx"* ]]; then
    echo "Creating macOS package"
      
    packageName="$name-app"
    packageFolder="$outputFolder/$packageName"
      
    rm -rf $packageFolder
    mkdir $packageFolder
      
    cp -r distribution/macOS/Feelarr.app $packageFolder
    mkdir -p $packageFolder/Feelarr.app/Contents/MacOS
      
    echo "Copying Binaries"
    cp -r $feelarrFolder/* $packageFolder/Feelarr.app/Contents/MacOS
      
    echo "Removing Update Folder"
    rm -r $packageFolder/Feelarr.app/Contents/MacOS/Feelarr.Update
              
    echo "Packaging macOS app Artifact"
    (cd $packageFolder; zip -rq "../../$artifactsFolder/$archiveName-app.zip" ./Feelarr.app)
  fi

  echo "Packaging Artifact"
  if [[ "$name" == *"linux"* ]] || [[ "$name" == *"osx"* ]] || [[ "$name" == *"freebsd"* ]]; then
    tar -zcf "./$artifactsFolder/$archiveName.tar.gz" -C $folderName Feelarr
	fi
    
  if [[ "$name" == *"win"* ]]; then
    if [ "$RUNNER_OS" = "Windows" ]
      then
        (cd $folderName; 7z a -tzip "../../../$artifactsFolder/$archiveName.zip" ./Feelarr)
      else
      (cd $folderName; zip -rq "../../../$artifactsFolder/$archiveName.zip" ./Feelarr)
    fi
	fi
done
