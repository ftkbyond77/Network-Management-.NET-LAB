# Jenkins with everything the pipeline needs.
FROM jenkins/jenkins:lts-jdk21
USER root
RUN curl -fsSL https://dot.net/v1/dotnet-install.sh -o /tmp/dotnet-install.sh \
 && bash /tmp/dotnet-install.sh --channel 10.0 --install-dir /usr/share/dotnet \
 && ln -s /usr/share/dotnet/dotnet /usr/bin/dotnet && rm /tmp/dotnet-install.sh
COPY --from=node:24-bookworm-slim /usr/local/bin/node /usr/local/bin/node
COPY --from=node:24-bookworm-slim /usr/local/lib/node_modules /usr/local/lib/node_modules
COPY --from=docker:27-cli /usr/local/bin/docker /usr/local/bin/docker
COPY --from=docker:27-cli /usr/local/libexec/docker/cli-plugins /usr/local/libexec/docker/cli-plugins
RUN ln -s ../lib/node_modules/npm/bin/npm-cli.js /usr/local/bin/npm \
 && ln -s ../lib/node_modules/npm/bin/npx-cli.js /usr/local/bin/npx \
 && apt-get update && apt-get install -y --no-install-recommends iputils-ping libicu-dev \
 && npx --yes playwright@1.66.1 install-deps chromium && rm -rf /var/lib/apt/lists/* /root/.npm
# The repository of this computer is mounted with another owner.
RUN git config --system --add safe.directory '*'
USER jenkins
RUN jenkins-plugin-cli --plugins workflow-aggregator git configuration-as-code job-dsl junit timestamper credentials-binding pipeline-stage-view
COPY jenkins.yaml /usr/share/jenkins/jenkins.yaml
ENV CASC_JENKINS_CONFIG=/usr/share/jenkins/jenkins.yaml \
    JAVA_OPTS="-Djenkins.install.runSetupWizard=false -Dhudson.plugins.git.GitSCM.ALLOW_LOCAL_CHECKOUT=true"
