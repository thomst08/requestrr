/*!

=========================================================
* Argon Dashboard React - v1.0.0
=========================================================

* Product Page: https://www.creative-tim.com/product/argon-dashboard-react
* Copyright 2019 Creative Tim (https://www.creative-tim.com)
* Licensed under MIT (https://github.com/creativetimofficial/argon-dashboard-react/blob/master/LICENSE.md)

* Coded by Creative Tim

=========================================================

* The above copyright notice and this permission notice shall be included in all copies or substantial portions of the Software.

*/

import { useEffect, useState } from "react";
import { useDispatch } from 'react-redux';
import { Alert } from "reactstrap";
import { getSettings } from "../store/actions/LoggingActions"
import { saveSettings } from "../store/actions/LoggingActions"
import { getLogs } from "../store/actions/LoggingActions"
import { getLogStats } from "../store/actions/LoggingActions"
import ValidatedTextbox from "../components/Inputs/ValidatedTextbox"
import MultiDropdown from "../components/Inputs/MultiDropdown.jsx";

// reactstrap components
import {
  Badge,
  Button,
  Card,
  CardHeader,
  CardBody,
  FormGroup,
  Form,
  Input,
  Container,
  Row,
  Col,
  Table
} from "reactstrap";
// core components
import UserHeader from "../components/Headers/UserHeader.jsx";


const logTypes = [
  { id: "MovieRequest", name: "Movie Requests" },
  { id: "MovieRequestDenied", name: "Movie Denied" },
  { id: "MovieRequestPending", name: "Movie Pending" },
  { id: "MovieRequestApproved", name: "Movie Approved" },
  { id: "MovieRequestDeclined", name: "Movie Declined" },
  { id: "TvShowRequest", name: "TV Show Requests" },
  { id: "TvShowRequestDenied", name: "TV Show Denied" },
  { id: "TvShowRequestPending", name: "TV Show Pending" },
  { id: "TvShowRequestApproved", name: "TV Show Approved" },
  { id: "TvShowRequestDeclined", name: "TV Show Declined" },
  { id: "MovieIssueReported", name: "Movie Issues" },
  { id: "TvShowIssueReported", name: "TV Show Issues" },
  { id: "MovieNotificationSubscribed", name: "Movie Notifications" },
  { id: "TvShowNotificationSubscribed", name: "TV Notifications" },
  { id: "MusicRequest", name: "Music Requests" },
  { id: "MusicRequestDenied", name: "Music Denied" },
  { id: "MusicNotificationSubscribed", name: "Music Notifications" },
  { id: "BookRequest", name: "Book Requests" },
  { id: "BookRequestDenied", name: "Book Denied" },
  { id: "BookNotificationSubscribed", name: "Book Notifications" },
];


function Logs() {
  const [isLoading, setIsLoading] = useState(true);
  const [isSaving, setIsSaving] = useState(false);
  const [saveAttempted, setSaveAttempted] = useState(false);
  const [saveSuccess, setSaveSuccess] = useState(false);
  const [saveError, setSaveError] = useState("");

  // Settings
  const [loggingEnabled, setLoggingEnabled] = useState(false);
  const [retentionDays, setRetentionDays] = useState("");
  const [isRetentionDaysValid, setIsRetentionDaysValid] = useState(false);
  const [discordLoggingEnabled, setDiscordLoggingEnabled] = useState(false);
  const [discordChannelId, setDiscordChannelId] = useState("");

  // Logs
  const [isLoadingLogs, setIsLoadingLogs] = useState(true);
  const [loadError, setLoadError] = useState("");
  const [logs, setLogs] = useState([]);
  const [filteredLogs, setFilteredLogs] = useState([]);
  const [filterUser, setFilterUser] = useState("");
  const [filterTypes, setFilterTypes] = useState([]);
  const [filterDays, setFilterDays] = useState(30);

  // Stats
  const [stats, setStats] = useState(null);

  const dispatch = useDispatch();


  useEffect(() => {
    dispatch(getSettings())
      .then(data => {
        setIsLoading(false);
        setLoggingEnabled(data.payload.enabled);
        setRetentionDays(data.payload.retentionDays);
        setDiscordLoggingEnabled(data.payload.discordLoggingEnabled);
        setDiscordChannelId(data.payload.discordChannelId);
      });
  }, []);


  useEffect(() => {
    loadLogs(filterDays);
  }, [filterDays]);


  useEffect(() => {
    filterLogs();
  }, [logs, filterUser, filterTypes]);


  useEffect(() => {
    if (!isSaving)
      return;

    if (isRetentionDaysValid) {
      dispatch(saveSettings({
        'enabled': loggingEnabled,
        'retentionDays': retentionDays,
        'discordLoggingEnabled': discordLoggingEnabled,
        'discordChannelId': discordChannelId
      }))
        .then(data => {
          setIsSaving(false);

          if (data.ok) {
            setSaveAttempted(true);
            setSaveError("");
            setSaveSuccess(true);
          } else {
            let error = "An unknown error occurred while saving.";

            if (typeof (data.error) === "string")
              error = data.error;

            setSaveAttempted(true);
            setSaveError(error);
            setSaveSuccess(false);
          }
        });
    } else {
      setIsSaving(false);
      setSaveAttempted(true);
      setSaveError("Some fields are invalid, please fix them before saving.");
      setSaveSuccess(false);
    }
  }, [isSaving]);




  const loadLogs = days => {
    setIsLoadingLogs(true);

    Promise.all([dispatch(getLogs(days)), dispatch(getLogStats(days))])
      .then(([logsData, statsData]) => {
        setIsLoadingLogs(false);

        if (logsData.ok && statsData.ok) {
          setLoadError("");
          setLogs(logsData.logs);
          setStats(statsData.stats);
        } else {
          setLoadError(!logsData.ok ? logsData.error : statsData.error);
        }
      });
  };

  const filterLogs = () => {
    let filtered = [...logs];

    if (filterUser) {
      filtered = filtered.filter(log =>
        log.username.toLowerCase().includes(filterUser.toLowerCase()) ||
        log.userId.includes(filterUser)
      );
    }

    if (filterTypes.length > 0) {
      filtered = filtered.filter(log => filterTypes.includes(log.logType));
    }

    setFilteredLogs(filtered);
  };

  const validateRetentionDays = value => {
    return /^\d+$/.test(value);
  };

  const onSaving = e => {
    e.preventDefault();

    if (!isSaving) {
      setIsRetentionDaysValid(validateRetentionDays(retentionDays));
      setIsSaving(true);
    }
  };

  const getLogTypeBadge = (logType) => {
    const typeMap = {
      "MovieRequest": { color: "success", text: "Movie Request" },
      "MovieRequestDenied": { color: "danger", text: "Movie Denied" },
      "MovieRequestPending": { color: "primary", text: "Movie Pending" },
      "MovieRequestApproved": { color: "success", text: "Movie Approved" },
      "MovieRequestDeclined": { color: "danger", text: "Movie Declined" },
      "MovieIssueReported": { color: "warning", text: "Movie Issue" },
      "MovieNotificationSubscribed": { color: "info", text: "Movie Notification" },
      "TvShowRequest": { color: "success", text: "TV Request" },
      "TvShowRequestDenied": { color: "danger", text: "TV Denied" },
      "TvShowRequestPending": { color: "primary", text: "TV Pending" },
      "TvShowRequestApproved": { color: "success", text: "TV Approved" },
      "TvShowRequestDeclined": { color: "danger", text: "TV Declined" },
      "TvShowIssueReported": { color: "warning", text: "TV Issue" },
      "TvShowNotificationSubscribed": { color: "info", text: "TV Notification" },
      "MusicRequest": { color: "success", text: "Music Request" },
      "MusicRequestDenied": { color: "danger", text: "Music Denied" },
      "MusicNotificationSubscribed": { color: "info", text: "Music Notification" },
      "BookRequest": { color: "success", text: "Book Request" },
      "BookRequestDenied": { color: "danger", text: "Book Denied" },
      "BookNotificationSubscribed": { color: "info", text: "Book Notification" }
    };
    
    const config = typeMap[logType] || { color: "secondary", text: logType };
    return <Badge color={config.color}>{config.text}</Badge>;
  };

  const formatTimestamp = (timestamp) => {
    return new Date(timestamp).toLocaleString();
  };


  return (
    <>
      <UserHeader title="Request Logs" description="View and manage request logging" />
      {/* Page content */}
      <Container className="mt--7" fluid>
        
        {/* Statistics Cards */}
        {stats && (
          <Row className="mb-4">
            <Col lg md="6">
              <Card className="card-stats mb-4 mb-xl-0">
                <CardBody>
                  <Row>
                    <div className="col">
                      <span className="h2 font-weight-bold mb-0">{stats.totalRequests}</span>
                      <h5 className="card-title text-uppercase text-muted mb-0">Total Requests</h5>
                    </div>
                    <Col className="col-auto">
                      <div className="icon icon-shape bg-info text-white rounded-circle shadow">
                        <i className="fas fa-list" />
                      </div>
                    </Col>
                  </Row>
                </CardBody>
              </Card>
            </Col>
            <Col lg md="6">
              <Card className="card-stats mb-4 mb-xl-0">
                <CardBody>
                  <Row>
                    <div className="col">
                      <span className="h2 font-weight-bold mb-0">{stats.movieRequests}</span>
                      <h5 className="card-title text-uppercase text-muted mb-0">Movies</h5>
                    </div>
                    <Col className="col-auto">
                      <div className="icon icon-shape bg-orange text-white rounded-circle shadow">
                        <i className="fas fa-film" />
                      </div>
                    </Col>
                  </Row>
                </CardBody>
              </Card>
            </Col>
            <Col lg md="6">
              <Card className="card-stats mb-4 mb-xl-0">
                <CardBody>
                  <Row>
                    <div className="col">
                      <span className="h2 font-weight-bold mb-0">{stats.tvShowRequests}</span>
                      <h5 className="card-title text-uppercase text-muted mb-0">TV Shows</h5>
                    </div>
                    <Col className="col-auto">
                      <div className="icon icon-shape bg-blue text-white rounded-circle shadow">
                        <i className="fas fa-tv" />
                      </div>
                    </Col>
                  </Row>
                </CardBody>
              </Card>
            </Col>
            <Col lg md="6">
              <Card className="card-stats mb-4 mb-xl-0">
                <CardBody>
                  <Row>
                    <div className="col">
                      <span className="h2 font-weight-bold mb-0">{stats.musicRequests}</span>
                      <h5 className="card-title text-uppercase text-muted mb-0">Music</h5>
                    </div>
                    <Col className="col-auto">
                      <div className="icon icon-shape bg-green text-white rounded-circle shadow">
                        <i className="fas fa-music" />
                      </div>
                    </Col>
                  </Row>
                </CardBody>
              </Card>
            </Col>
            <Col lg md="6">
              <Card className="card-stats mb-4 mb-xl-0">
                <CardBody>
                  <Row>
                    <div className="col">
                      <span className="h2 font-weight-bold mb-0">{stats.bookRequests}</span>
                      <h5 className="card-title text-uppercase text-muted mb-0">Books</h5>
                    </div>
                    <Col className="col-auto">
                      <div className="icon icon-shape bg-pink text-white rounded-circle shadow">
                        <i className="fas fa-book" />
                      </div>
                    </Col>
                  </Row>
                </CardBody>
              </Card>
            </Col>
            <Col lg md="6">
              <Card className="card-stats mb-4 mb-xl-0">
                <CardBody>
                  <Row>
                    <div className="col">
                      <span className="h2 font-weight-bold mb-0">{stats.deniedRequests}</span>
                      <h5 className="card-title text-uppercase text-muted mb-0">Denied</h5>
                    </div>
                    <Col className="col-auto">
                      <div className="icon icon-shape bg-danger text-white rounded-circle shadow">
                        <i className="fas fa-ban" />
                      </div>
                    </Col>
                  </Row>
                </CardBody>
              </Card>
            </Col>
          </Row>
        )}

        <Row>
          <Col className="order-xl-1" xl="12">
            {/* Settings Card */}
            <Card className="bg-secondary shadow mb-4">
              <CardHeader className="bg-white border-0">
                <Row className="align-items-center">
                  <Col xs="8">
                    <h3 className="mb-0">Logging Settings</h3>
                  </Col>
                </Row>
              </CardHeader>
              <CardBody className={isLoading ? "fade" : "fade show"}>
                <Form className="complex">
                  <div className="pl-lg-4">
                    <Row>
                      <Col md="12">
                        <FormGroup className="custom-control custom-control-alternative custom-checkbox mb-3">
                          <Input
                            className="custom-control-input"
                            id="loggingEnabled"
                            type="checkbox"
                            checked={loggingEnabled}
                            onChange={(e) => setLoggingEnabled(e.target.checked)}
                          />
                          <label
                            className="custom-control-label"
                            htmlFor="loggingEnabled">
                            Enable request logging
                          </label>
                        </FormGroup>
                      </Col>
                    </Row>
                    <Row>
                      <Col lg="6">
                        <ValidatedTextbox
                          name="Retention (Days)"
                          placeholder="Enter number of days"
                          alertClassName="mt-3 mb-0"
                          errorMessage="Please enter a whole number of days (0 = forever)."
                          value={retentionDays}
                          validation={validateRetentionDays}
                          onChange={newRetentionDays => setRetentionDays(newRetentionDays)}
                          onValidate={isValid => setIsRetentionDaysValid(isValid)} />
                        <small className="text-muted">Number of days to keep logs (0 = forever)</small>
                      </Col>
                    </Row>
                    <Row>
                      <Col md="12">
                        <FormGroup className="custom-control custom-control-alternative custom-checkbox mb-3">
                          <Input
                            className="custom-control-input"
                            id="discordLoggingEnabled"
                            type="checkbox"
                            checked={discordLoggingEnabled}
                            onChange={(e) => setDiscordLoggingEnabled(e.target.checked)}
                          />
                          <label
                            className="custom-control-label"
                            htmlFor="discordLoggingEnabled">
                            Enable Discord channel logging
                          </label>
                        </FormGroup>
                      </Col>
                    </Row>
                    {discordLoggingEnabled && (
                      <Row>
                        <Col lg="6">
                          <MultiDropdown
                            name="Discord Channel ID"
                            create={true}
                            searchable={true}
                            placeholder="Enter channel ID here."
                            labelField="name"
                            valueField="id"
                            dropdownHandle={false}
                            selectedItems={discordChannelId ? [{ name: discordChannelId, id: discordChannelId }] : []}
                            items={discordChannelId ? [{ name: discordChannelId, id: discordChannelId }] : []}
                            onChange={newChannels => setDiscordChannelId(newChannels.filter(x => /\S/.test(x.id)).map(x => x.id.trim().replace(/#/g, '')).pop() || "")}
                          />
                          <small className="text-muted">Right-click channel → Copy ID (requires Developer Mode)</small>
                        </Col>
                      </Row>
                    )}
                    <Row>
                      <Col>
                        <FormGroup className="mt-4">
                          {
                            saveAttempted && !isSaving ?
                              !saveSuccess ? (
                                <Alert className="text-center" color="danger">
                                  <strong>{saveError}</strong>
                                </Alert>)
                                : <Alert className="text-center" color="success">
                                  <strong>Settings updated successfully.</strong>
                                </Alert>
                              : null
                          }
                        </FormGroup>
                        <FormGroup className="text-right">
                          <button className="btn btn-icon btn-3 btn-primary" onClick={onSaving} disabled={isSaving} type="button">
                            <span className="btn-inner--icon"><i className="fas fa-save"></i></span>
                            <span className="btn-inner--text">Save Changes</span>
                          </button>
                        </FormGroup>
                      </Col>
                    </Row>
                  </div>
                </Form>
              </CardBody>
            </Card>

            {/* Logs Table Card */}
            <Card className="shadow">
              <CardHeader className="border-0">
                <Row className="align-items-center">
                  <Col xs="6">
                    <h3 className="mb-0">Request Logs</h3>
                  </Col>
                  <Col xs="6" className="text-right">
                    <Button
                      color="primary"
                      size="sm"
                      onClick={() => loadLogs(filterDays)}>
                      <i className="fas fa-sync" /> Refresh
                    </Button>
                  </Col>
                </Row>
                <Row className="mt-3">
                  <Col lg="4">
                    <FormGroup>
                      <label className="form-control-label" htmlFor="filterUser">User</label>
                      <Input
                        id="filterUser"
                        className="form-control-alternative"
                        placeholder="Filter by user..."
                        type="text"
                        value={filterUser}
                        onChange={(e) => setFilterUser(e.target.value)}
                      />
                    </FormGroup>
                  </Col>
                  <Col lg="4">
                    <MultiDropdown
                      name="Type"
                      searchable={true}
                      placeholder="All types"
                      items={logTypes}
                      selectedItems={logTypes.filter(x => filterTypes.includes(x.id))}
                      onChange={newTypes => setFilterTypes(newTypes.map(x => x.id))} />
                  </Col>
                  <Col lg="4">
                    <FormGroup>
                      <label className="form-control-label" htmlFor="filterDays">Time period</label>
                      <Input
                        id="filterDays"
                        className="form-control-alternative"
                        type="select"
                        value={filterDays}
                        onChange={e => setFilterDays(Number(e.target.value))}>
                        <option value="7">Last 7 Days</option>
                        <option value="30">Last 30 Days</option>
                        <option value="90">Last 90 Days</option>
                        <option value="365">Last Year</option>
                      </Input>
                    </FormGroup>
                  </Col>
                </Row>
              </CardHeader>
              <Table className="align-items-center table-flush" responsive>
                <thead className="thead-light">
                  <tr>
                    <th scope="col">Time</th>
                    <th scope="col">User</th>
                    <th scope="col">Type</th>
                    <th scope="col">Title</th>
                    <th scope="col">Details</th>
                    <th scope="col">Status</th>
                  </tr>
                </thead>
                <tbody>
                  {filteredLogs.length === 0 ? (
                    <tr>
                      <td colSpan="6" className="text-center">
                        {isLoadingLogs ? "Loading logs..." : loadError ? loadError : "No logs found"}
                      </td>
                    </tr>
                  ) : (
                    filteredLogs.map((log, index) => (
                      <tr key={index}>
                        <td>{formatTimestamp(log.timestamp)}</td>
                        <td>
                          <div className="d-flex flex-column">
                            <span className="mb-0 text-sm font-weight-bold">{log.username}</span>
                            <small className="text-muted">{log.userId}</small>
                          </div>
                        </td>
                        <td>{getLogTypeBadge(log.logType)}</td>
                        <td className="font-weight-bold">{log.title}</td>
                        <td className="text-wrap" style={{ minWidth: '200px' }}>
                          <small className="text-muted">{log.details}</small>
                        </td>
                        <td>
                          {log.success ? (
                            <Badge color="success">Success</Badge>
                          ) : (
                            <span>
                              <Badge color="danger">Failed</Badge>
                              {log.reason && (
                                <div><small className="text-muted">{log.reason}</small></div>
                              )}
                            </span>
                          )}
                        </td>
                      </tr>
                    ))
                  )}
                </tbody>
              </Table>
            </Card>
          </Col>
        </Row>
      </Container>
    </>
  );
}

export default Logs;
